using Microsoft.EntityFrameworkCore;

namespace DataAccess.Repositories;

/// <summary>Soft-deletes fridges with everything in them. Call inside a transaction.</summary>
internal static class FridgeDeletion
{
    /// <returns>How many of the fridges existed.</returns>
    public static async Task<int> SoftDeleteAsync(
        AppDbContext db,
        IReadOnlyCollection<Guid> fridgeIds,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        var deleted = await db
            .Fridges.Where(f => fridgeIds.Contains(f.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.DeletedAt, now), ct);
        if (deleted == 0)
            return 0;

        await db
            .FridgeMembers.Where(m => fridgeIds.Contains(m.FridgeId))
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.DeletedAt, now), ct);
        // Before the containers: the items reach the fridge through containers that are still visible.
        await db
            .Items.Where(i =>
                db.Containers.Any(c => c.Id == i.ContainerId && fridgeIds.Contains(c.FridgeId))
            )
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.DeletedAt, now), ct);
        await db
            .Containers.Where(c => fridgeIds.Contains(c.FridgeId))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DeletedAt, now), ct);
        await db
            .NotificationSettings.Where(n => fridgeIds.Contains(n.FridgeId))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.DeletedAt, now), ct);
        await db
            .NotificationRecipients.Where(r => fridgeIds.Contains(r.FridgeId))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.DeletedAt, now), ct);
        return deleted;
    }
}
