using DataAccess.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DataAccess.Repositories;

public class DataPurgeRepository(AppDbContext db) : IDataPurgeRepository
{
    // Any constant, as long as nothing else takes the same advisory lock.
    private const long LockKey = 7_301_030;

    // Raw SQL, so the soft-delete query filters don't hide the rows. A fridge or container that is due takes
    // everything under it with it, whatever that row's own deleted_at says. Rows nothing points at come last
    // in each group; the order is what keeps the foreign keys happy.
    private const string DueFridges = "(SELECT id FROM fridges WHERE deleted_at < @cutoff)";
    private const string DueContainers =
        $"(SELECT id FROM containers WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges})";
    private const string DueItems =
        $"(SELECT id FROM items WHERE deleted_at < @cutoff OR container_id IN {DueContainers})";

    private static readonly string[] Statements =
    [
        $"DELETE FROM notification_dispatches WHERE deleted_at < @cutoff OR item_id IN {DueItems}",
        $"DELETE FROM activity_log_entries WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges}"
            + $" OR item_id IN {DueItems}",
        $"DELETE FROM pending_scans WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges}",
        $"UPDATE pending_scans SET confirmed_item_id = NULL WHERE confirmed_item_id IN {DueItems}",
        $"DELETE FROM items WHERE id IN {DueItems}",
        $"DELETE FROM containers WHERE id IN {DueContainers}",
        $"DELETE FROM fridge_members WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges}",
        $"DELETE FROM fridge_notification_settings WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges}",
        $"DELETE FROM fridge_notification_recipients WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges}",
        $"DELETE FROM expiry_overrides WHERE deleted_at < @cutoff OR fridge_id IN {DueFridges}",
        $"DELETE FROM esp32_devices WHERE fridge_id IN {DueFridges}",
        "DELETE FROM fridges WHERE deleted_at < @cutoff",
    ];

    public async Task<int> PurgeAsync(DateTimeOffset cutoff, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Released when the transaction ends. A second API instance skips this run instead of waiting.
        var locked = await db
            .Database.SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({LockKey}) AS \"Value\"")
            .SingleAsync(ct);
        if (!locked)
            return 0;

        var removed = 0;
        foreach (var statement in Statements)
        {
            removed += await db.Database.ExecuteSqlRawAsync(
                statement,
                [new NpgsqlParameter("cutoff", cutoff)],
                ct
            );
        }

        await transaction.CommitAsync(ct);
        return removed;
    }
}
