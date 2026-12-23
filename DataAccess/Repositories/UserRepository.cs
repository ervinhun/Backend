using DataAccess.Entities;
using DataAccess.Exceptions;
using DataAccess.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DataAccess.Repositories;

public class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        db
            .Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email && u.DeletedAt == null, ct);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && u.DeletedAt == null, ct);

    // users.email is UNIQUE across soft-deleted rows too, so check all of them.
    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        db.Users.AnyAsync(u => u.Email == email, ct);

    public Task<User?> GetByLoginAsync(
        string provider,
        string providerUserId,
        CancellationToken ct = default
    ) =>
        db
            .UserLogins.AsNoTracking()
            .Where(l =>
                l.Provider == provider
                && l.ProviderUserId == providerUserId
                && l.IsActive
                && l.DeletedAt == null
            )
            .Join(db.Users.Where(u => u.DeletedAt == null), l => l.UserId, u => u.Id, (_, u) => u)
            .FirstOrDefaultAsync(ct);

    public async Task<User> AddAsync(User user, CancellationToken ct = default)
    {
        db.Users.Add(user);
        await SaveAsync("A user with this email or external login already exists.", ct);
        return user;
    }

    public async Task AddLoginAsync(UserLogin login, CancellationToken ct = default)
    {
        db.UserLogins.Add(login);
        await SaveAsync("This external login is already linked.", ct);
    }

    public Task SetDisplayNameAsync(Guid id, string displayName, CancellationToken ct = default) =>
        db
            .Users.Where(u => u.Id == id && u.DeletedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.DefaultDisplayName, displayName), ct);

    public async Task SetEmailAsync(Guid id, string email, CancellationToken ct = default)
    {
        try
        {
            await db
                .Users.Where(u => u.Id == id && u.DeletedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, email), ct);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException
                    is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            )
        {
            throw new DuplicateKeyException("A user with this email already exists.", ex);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new DuplicateKeyException("A user with this email already exists.", ex);
        }
    }

    public Task SetNotificationsEnabledAsync(
        Guid id,
        bool enabled,
        CancellationToken ct = default
    ) =>
        db
            .Users.Where(u => u.Id == id && u.DeletedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.NotificationsEnabled, enabled), ct);

    public Task SetPasswordHashAsync(
        Guid id,
        string passwordHash,
        CancellationToken ct = default
    ) =>
        db
            .Users.Where(u => u.Id == id && u.DeletedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, passwordHash), ct);

    public async Task<DeleteAccountStatus> DeleteAccountAsync(
        Guid id,
        DateTimeOffset now,
        CancellationToken ct = default
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Same lock as creating a fridge, so one can't be created or joined while the account goes.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM users WHERE id = {id} FOR UPDATE", ct);

        var owned = await db
            .FridgeMembers.Where(m => m.UserId == id && m.IsOwner)
            .Select(m => m.FridgeId)
            .ToListAsync(ct);
        if (await db.FridgeMembers.AnyAsync(m => owned.Contains(m.FridgeId) && m.UserId != id, ct))
            return DeleteAccountStatus.OwnsSharedFridge;

        await FridgeDeletion.SoftDeleteAsync(db, owned, now, ct);

        // IgnoreQueryFilters: memberships already left or expired also hold the name.
        await db
            .FridgeMembers.IgnoreQueryFilters()
            .Where(m => m.UserId == id)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(m => m.DisplayName, (string?)null)
                        .SetProperty(m => m.DeletedAt, m => m.DeletedAt ?? now),
                ct
            );
        await db
            .UserLogins.Where(l => l.UserId == id && l.DeletedAt == null)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(l => l.ProviderUserId, string.Empty)
                        .SetProperty(l => l.IsActive, false)
                        .SetProperty(l => l.DeletedAt, now),
                ct
            );
        await db
            .UserSessions.Where(d => d.UserId == id && d.DeletedAt == null)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(d => d.DeletedAt, now)
                        .SetProperty(d => d.IsActive, false)
                        .SetProperty(d => d.PushToken, (string?)null)
                        .SetProperty(d => d.PhoneModel, (string?)null)
                        .SetProperty(d => d.RefreshTokenHash, (string?)null)
                        .SetProperty(d => d.RefreshTokenExpiresAt, (DateTimeOffset?)null),
                ct
            );
        // The real email is replaced, so it is free to sign up with again.
        await db
            .Users.Where(u => u.Id == id && u.DeletedAt == null)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(u => u.Email, $"deleted-{id:N}@deleted.invalid")
                        .SetProperty(u => u.DefaultDisplayName, string.Empty)
                        .SetProperty(u => u.PasswordHash, (string?)null)
                        .SetProperty(u => u.DeletedAt, now),
                ct
            );

        await transaction.CommitAsync(ct);
        return DeleteAccountStatus.Deleted;
    }

    private async Task SaveAsync(string duplicateMessage, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException
                    is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            )
        {
            throw new DuplicateKeyException(duplicateMessage, ex);
        }
    }
}
