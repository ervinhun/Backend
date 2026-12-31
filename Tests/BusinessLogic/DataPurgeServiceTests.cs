using BusinessLogic.Options;
using BusinessLogic.Services;
using DataAccess.Entities;
using DataAccess.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Tests.Database;

namespace Tests.BusinessLogic;

public class DataPurgeServiceTests(PostgresFixture database) : DatabaseTest(database)
{
    private static readonly DateTimeOffset Now = new(2030, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Old = Now.AddDays(-31);
    private static readonly DateTimeOffset Recent = Now.AddDays(-29);

    private DataPurgeService Service =>
        new(
            new DataPurgeRepository(Database.CreateDbContext()),
            Options.Create(new RetentionOptions { PurgeAfterDays = 30 }),
            new FakeTimeProvider(Now)
        );

    private async Task<User> AddUserAsync()
    {
        await using var db = Database.CreateDbContext();
        var user = new User
        {
            Email = $"{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            DefaultDisplayName = "Anna",
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>A fridge with a member, a container, one item, a dispatch for it and notification settings.</summary>
    private async Task<(Fridge Fridge, Container Container, Item Item)> AddFridgeAsync(User user)
    {
        await using var db = Database.CreateDbContext();
        var fridge = new Fridge
        {
            Name = "Home",
            InviteCode = Guid.NewGuid().ToString("N")[..8],
            CreatedByUserId = user.Id,
        };
        db.Fridges.Add(fridge);
        await db.SaveChangesAsync();
        db.FridgeMembers.Add(
            new FridgeMember
            {
                FridgeId = fridge.Id,
                UserId = user.Id,
                IsOwner = true,
            }
        );
        db.NotificationSettings.Add(new FridgeNotificationSettings { FridgeId = fridge.Id });
        var container = new Container
        {
            FridgeId = fridge.Id,
            Name = "Shelf",
            ContainerType = ContainerType.Fridge,
        };
        db.Containers.Add(container);
        await db.SaveChangesAsync();
        var item = new Item
        {
            ContainerId = container.Id,
            Name = "Milk",
            AddedByUserId = user.Id,
            AddedAt = new DateOnly(2030, 1, 1),
            ExpiryDate = new DateOnly(2030, 1, 6),
        };
        db.Items.Add(item);
        await db.SaveChangesAsync();
        db.NotificationDispatches.Add(
            new NotificationDispatch { ItemId = item.Id, Stage = NotificationStage.Warning }
        );
        await db.SaveChangesAsync();
        return (fridge, container, item);
    }

    /// <summary>Soft-deletes the whole fridge at <paramref name="at"/>, like FridgeDeletion does.</summary>
    private async Task DeleteFridgeAsync(Fridge fridge, DateTimeOffset at)
    {
        await using var db = Database.CreateDbContext();
        await db
            .Fridges.Where(f => f.Id == fridge.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.DeletedAt, at));
        await db
            .FridgeMembers.Where(m => m.FridgeId == fridge.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.DeletedAt, at));
        await db
            .Items.Where(i =>
                db.Containers.Any(c => c.Id == i.ContainerId && c.FridgeId == fridge.Id)
            )
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.DeletedAt, at));
        await db
            .Containers.Where(c => c.FridgeId == fridge.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DeletedAt, at));
        await db
            .NotificationSettings.Where(n => n.FridgeId == fridge.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.DeletedAt, at));
    }

    private async Task<(int Fridges, int Members, int Containers, int Items, int Dispatches, int Settings)> CountAsync()
    {
        await using var db = Database.CreateDbContext();
        return (
            await db.Fridges.IgnoreQueryFilters().CountAsync(),
            await db.FridgeMembers.IgnoreQueryFilters().CountAsync(),
            await db.Containers.IgnoreQueryFilters().CountAsync(),
            await db.Items.IgnoreQueryFilters().CountAsync(),
            await db.NotificationDispatches.IgnoreQueryFilters().CountAsync(),
            await db.NotificationSettings.IgnoreQueryFilters().CountAsync()
        );
    }

    [Fact]
    public async Task Purge_RemovesAFridgeDeletedOverThirtyDaysAgoWithEverythingInIt()
    {
        var user = await AddUserAsync();
        var (fridge, _, _) = await AddFridgeAsync(user);
        await DeleteFridgeAsync(fridge, Old);

        var removed = await Service.PurgeAsync();

        Assert.Equal((0, 0, 0, 0, 0, 0), await CountAsync());
        Assert.Equal(6, removed);
        // The user row stays: items and fridges elsewhere point at it.
        await using var db = Database.CreateDbContext();
        Assert.True(await db.Users.AnyAsync(u => u.Id == user.Id));
    }

    [Fact]
    public async Task Purge_KeepsAFridgeDeletedLessThanThirtyDaysAgo()
    {
        var user = await AddUserAsync();
        var (fridge, _, _) = await AddFridgeAsync(user);
        await DeleteFridgeAsync(fridge, Recent);

        var removed = await Service.PurgeAsync();

        Assert.Equal(0, removed);
        Assert.Equal((1, 1, 1, 1, 1, 1), await CountAsync());
    }

    [Fact]
    public async Task Purge_RemovesOnlyTheOldDeletedItemAndKeepsTheFridge()
    {
        var user = await AddUserAsync();
        var (fridge, container, oldItem) = await AddFridgeAsync(user);
        await using (var db = Database.CreateDbContext())
        {
            db.Items.Add(
                new Item
                {
                    ContainerId = container.Id,
                    Name = "Eggs",
                    AddedByUserId = user.Id,
                    AddedAt = new DateOnly(2030, 1, 1),
                    ExpiryDate = new DateOnly(2030, 2, 1),
                }
            );
            await db.SaveChangesAsync();
            await db.Items.Where(i => i.Id == oldItem.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.DeletedAt, Old));
        }

        await Service.PurgeAsync();

        await using var check = Database.CreateDbContext();
        var left = await check.Items.IgnoreQueryFilters().Select(i => i.Name).ToListAsync();
        Assert.Equal(["Eggs"], left);
        Assert.Equal(0, await check.NotificationDispatches.IgnoreQueryFilters().CountAsync());
        Assert.True(await check.Fridges.AnyAsync(f => f.Id == fridge.Id));
    }

    [Fact]
    public async Task Purge_RemovesAMemberWhoLeftOverThirtyDaysAgoButNotTheFridge()
    {
        var owner = await AddUserAsync();
        var guest = await AddUserAsync();
        var (fridge, _, _) = await AddFridgeAsync(owner);
        await using (var db = Database.CreateDbContext())
        {
            db.FridgeMembers.Add(new FridgeMember { FridgeId = fridge.Id, UserId = guest.Id, DeletedAt = Old });
            await db.SaveChangesAsync();
        }

        await Service.PurgeAsync();

        await using var check = Database.CreateDbContext();
        var members = await check.FridgeMembers.IgnoreQueryFilters().Select(m => m.UserId).ToListAsync();
        Assert.Equal([owner.Id], members);
    }

    [Fact]
    public async Task Purge_LeavesOtherFridgesAlone()
    {
        var user = await AddUserAsync();
        var (gone, _, _) = await AddFridgeAsync(user);
        await AddFridgeAsync(user);
        await DeleteFridgeAsync(gone, Old);

        await Service.PurgeAsync();

        Assert.Equal((1, 1, 1, 1, 1, 1), await CountAsync());
    }

    [Fact]
    public async Task Purge_RemovesRowsOfOtherTablesThatPointAtDueData()
    {
        var user = await AddUserAsync();
        var (due, _, _) = await AddFridgeAsync(user);
        var (live, _, liveItem) = await AddFridgeAsync(user);
        await DeleteFridgeAsync(due, Old);
        await using (var db = Database.CreateDbContext())
        {
            var device = Guid.NewGuid();
            await db.Database.ExecuteSqlAsync($"INSERT INTO esp32_devices (id, fridge_id) VALUES ({device}, {due.Id})");
            await db.Database.ExecuteSqlAsync($"INSERT INTO expiry_overrides (fridge_id, expiry_days, created_by_user_id) VALUES ({due.Id}, 5, {user.Id})");
            await db.Database.ExecuteSqlAsync($"INSERT INTO pending_scans (fridge_id, esp32_device_id, barcode) VALUES ({due.Id}, {device}, '1')");
            await db.Database.ExecuteSqlAsync($"INSERT INTO activity_log_entries (fridge_id, user_id, action) VALUES ({due.Id}, {user.Id}, 'added')");
            // A live fridge's rows that point at an item that is due to go.
            await db.Database.ExecuteSqlAsync($"INSERT INTO pending_scans (fridge_id, barcode, confirmed_item_id) VALUES ({live.Id}, '2', {liveItem.Id})");
            await db.Database.ExecuteSqlAsync($"INSERT INTO activity_log_entries (fridge_id, user_id, item_id, action) VALUES ({live.Id}, {user.Id}, {liveItem.Id}, 'added')");
            await db.Items.Where(i => i.Id == liveItem.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.DeletedAt, Old));
        }

        await Service.PurgeAsync();

        await using var check = Database.CreateDbContext();
        Assert.Equal(0, await check.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM esp32_devices").SingleAsync());
        Assert.Equal(0, await check.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM expiry_overrides").SingleAsync());
        Assert.Equal(0, await check.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM activity_log_entries").SingleAsync());
        // The live fridge's scan stays, but no longer points at the removed item.
        Assert.Equal(1, await check.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pending_scans WHERE confirmed_item_id IS NULL").SingleAsync());
        Assert.Equal(1, await check.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pending_scans").SingleAsync());
    }
}
