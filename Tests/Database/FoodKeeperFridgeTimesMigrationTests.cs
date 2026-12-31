using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Tests.Database;

/// <summary>
/// V8 on a database seeded before the fix: the fixture's database is seeded from the corrected
/// foodkeeper.json, so each test puts a type back as the first seed had it.
/// </summary>
public class FoodKeeperFridgeTimesMigrationTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Milk = "Milk (plain or flavored)";

    [Fact]
    public async Task Migration_FillsInAFridgeTimeTheFirstSeedLacked()
    {
        await using var db = Database.CreateDbContext();
        await SetMilkAsync(db, fridgeDays: null, defaultDays: 90);

        await RunMigrationAsync(db);

        var milk = await db.ProductTypes.AsNoTracking().SingleAsync(t => t.Name == Milk);
        Assert.Equal(7, milk.FridgeExpiryDays);
        Assert.Equal(7, milk.DefaultExpiryDays);
        Assert.Equal(90, milk.FreezerExpiryDays);
    }

    [Fact]
    public async Task Migration_LeavesAnEditedTypeAsItIs()
    {
        await using var db = Database.CreateDbContext();
        await SetMilkAsync(db, fridgeDays: 5, defaultDays: 5);

        try
        {
            await RunMigrationAsync(db);

            var milk = await db.ProductTypes.AsNoTracking().SingleAsync(t => t.Name == Milk);
            Assert.Equal(5, milk.FridgeExpiryDays);
            Assert.Equal(5, milk.DefaultExpiryDays);
        }
        finally
        {
            await SetMilkAsync(db, fridgeDays: 7, defaultDays: 7);
        }
    }

    private static Task SetMilkAsync(AppDbContext db, int? fridgeDays, int defaultDays) =>
        db
            .ProductTypes.Where(t => t.Name == Milk)
            .ExecuteUpdateAsync(s =>
                s.SetProperty(t => t.FridgeExpiryDays, fridgeDays)
                    .SetProperty(t => t.DefaultExpiryDays, defaultDays)
            );

    private static async Task RunMigrationAsync(AppDbContext db) =>
        await db.Database.ExecuteSqlRawAsync(
            await File.ReadAllTextAsync(
                Path.Combine(
                    PostgresFixture.FindMigrationsDirectory(),
                    "V8__foodkeeper_fridge_times.sql"
                )
            )
        );
}
