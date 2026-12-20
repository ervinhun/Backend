using DataAccess.Entities;

namespace DataAccess.Interfaces;

public interface IUserRepository
{
    /// <summary>Finds a non-deleted user by exact (already normalized) email.</summary>
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);

    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>True if any user, including soft-deleted ones, holds this email.</summary>
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);

    /// <summary>Finds the non-deleted user an active, non-deleted external login belongs to.</summary>
    Task<User?> GetByLoginAsync(
        string provider,
        string providerUserId,
        CancellationToken ct = default
    );

    /// <summary>Inserts the user together with any entries in <see cref="User.Logins"/>.</summary>
    Task<User> AddAsync(User user, CancellationToken ct = default);

    Task SetDisplayNameAsync(Guid id, string displayName, CancellationToken ct = default);

    /// <summary>Throws <see cref="DataAccess.Exceptions.DuplicateKeyException"/> if another account holds the email.</summary>
    Task SetEmailAsync(Guid id, string email, CancellationToken ct = default);

    Task SetNotificationsEnabledAsync(Guid id, bool enabled, CancellationToken ct = default);

    Task SetPasswordHashAsync(Guid id, string passwordHash, CancellationToken ct = default);

    /// <summary>Links an external login to an existing user.</summary>
    Task AddLoginAsync(UserLogin login, CancellationToken ct = default);

    /// <summary>
    /// Erases the account: fridges only this user is in are deleted, they leave the others, and their email,
    /// name, password, logins and devices are wiped. The row stays, anonymised, as items and fridges point to it.
    /// Returns <see cref="DeleteAccountStatus.OwnsSharedFridge"/> and changes nothing if they own a fridge with other members.
    /// </summary>
    Task<DeleteAccountStatus> DeleteAccountAsync(
        Guid id,
        DateTimeOffset now,
        CancellationToken ct = default
    );
}
