using System.Text.RegularExpressions;
using DataAccess;
using DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace Tests.Database;

/// <summary>
/// V8 on a database seeded before the fix: the fixture's database is seeded from the corrected
/// foodkeeper.json, so each test puts the types back as the first seed had them, and restores them.
/// </summary>
public partial class FoodKeeperFridgeTimesMigrationTests(PostgresFixture database)
    : DatabaseTest(database)
{
    private const string Migration = "V8__foodkeeper_fridge_times.sql";

    /// <summary>The (category, name) rows of the migration's VALUES list, read from the file itself.</summary>
    private static readonly (string Category, string Name, int FridgeDays, int? PantryDays)[] Fixed =
    [
        .. ValuesRow()
            .Matches(File.ReadAllText(MigrationPath()))
            .Select(m =>
                (
                    m.Groups[1].Value,
                    m.Groups[2].Value,
                    int.Parse(m.Groups[3].Value),
                    m.Groups[4].Value == "NULL" ? (int?)null : int.Parse(m.Groups[4].Value)
                )
            ),
    ];

    [Fact]
    public void Migration_MatchesTheSeed()
    {
        Assert.NotEmpty(Fixed);
        foreach (var (category, name, fridgeDays, pantryDays) in Fixed)
        {
            // Throws for a category or name the seed doesn't have, e.g. a typo.
            var seed = FoodKeeperSeed.Find(category, name);
            Assert.Equal(seed.FridgeDays, fridgeDays);
            if (pantryDays is not null)
                Assert.Equal(seed.PantryDays, pantryDays);
        }
    }

    [Fact]
    public async Task Migration_FillsInEachTimeTheFirstSeedLacked()
    {
        await using var db = Database.CreateDbContext();
        try
        {
            foreach (var row in Fixed)
                await SetAsFirstSeededAsync(db, row);

            await RunMigrationAsync(db);

            foreach (var (category, name, _, _) in Fixed)
            {
                var seed = FoodKeeperSeed.Find(category, name);
                var type = await Type(db, category, name).AsNoTracking().SingleAsync();
                Assert.Equal(seed.FridgeDays, type.FridgeExpiryDays);
                Assert.Equal(seed.PantryDays, type.PantryExpiryDays);
                Assert.Equal(seed.FreezerDays, type.FreezerExpiryDays);
                Assert.Equal(seed.FridgeDays, type.DefaultExpiryDays);
            }
        }
        finally
        {
            foreach (var (category, name, _, _) in Fixed)
                await RestoreAsync(db, category, name);
        }
    }

    [Fact]
    public async Task Migration_LeavesAnEditedTypeAsItIs()
    {
        await using var db = Database.CreateDbContext();
        var (category, name, _, _) = Fixed[0];
        try
        {
            await Type(db, category, name)
                .ExecuteUpdateAsync(s =>
                    s.SetProperty(t => t.FridgeExpiryDays, 5)
                        .SetProperty(t => t.DefaultExpiryDays, 5)
                );

            await RunMigrationAsync(db);

            var type = await Type(db, category, name).AsNoTracking().SingleAsync();
            Assert.Equal(5, type.FridgeExpiryDays);
            Assert.Equal(5, type.DefaultExpiryDays);
        }
        finally
        {
            await RestoreAsync(db, category, name);
        }
    }

    [Fact]
    public async Task Migration_LeavesADeletedTypeAsItIs()
    {
        await using var db = Database.CreateDbContext();
        var row = Fixed[0];
        try
        {
            await SetAsFirstSeededAsync(db, row);
            await Type(db, row.Category, row.Name)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.DeletedAt, DateTimeOffset.UtcNow));

            await RunMigrationAsync(db);

            var type = await Type(db, row.Category, row.Name).AsNoTracking().SingleAsync();
            Assert.Null(type.FridgeExpiryDays);
        }
        finally
        {
            await RestoreAsync(db, row.Category, row.Name);
        }
    }

    private static IQueryable<ProductType> Type(
        AppDbContext db,
        string category,
        string name
    ) =>
        db
            .ProductTypes.IgnoreQueryFilters()
            .Where(t => t.Category!.Name == category && t.Name == name);

    // As the first seed had it: no fridge time, nor the pantry time V8 adds, and the default
    // DbInitializer then picked, the pantry time or else the freezer time.
    private static Task SetAsFirstSeededAsync(
        AppDbContext db,
        (string Category, string Name, int FridgeDays, int? PantryDays) row
    )
    {
        var seed = FoodKeeperSeed.Find(row.Category, row.Name);
        var pantryDays = row.PantryDays is null ? seed.PantryDays : null;
        return Type(db, row.Category, row.Name)
            .ExecuteUpdateAsync(s =>
                s.SetProperty(t => t.FridgeExpiryDays, (int?)null)
                    .SetProperty(t => t.PantryExpiryDays, pantryDays)
                    .SetProperty(t => t.DefaultExpiryDays, pantryDays ?? seed.FreezerDays!.Value)
            );
    }

    private static Task RestoreAsync(AppDbContext db, string category, string name)
    {
        var seed = FoodKeeperSeed.Find(category, name);
        return Type(db, category, name)
            .ExecuteUpdateAsync(s =>
                s.SetProperty(t => t.FridgeExpiryDays, seed.FridgeDays)
                    .SetProperty(t => t.PantryExpiryDays, seed.PantryDays)
                    .SetProperty(
                        t => t.DefaultExpiryDays,
                        (seed.FridgeDays ?? seed.PantryDays ?? seed.FreezerDays)!.Value
                    )
                    .SetProperty(t => t.DeletedAt, (DateTimeOffset?)null)
            );
    }

    private static async Task RunMigrationAsync(AppDbContext db) =>
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(MigrationPath()));

    private static string MigrationPath() =>
        Path.Combine(PostgresFixture.FindMigrationsDirectory(), Migration);

    // ('Dairy & Eggs',   'Milk (plain or flavored)', 7,  NULL),
    [GeneratedRegex(@"\('([^']+)',\s*'([^']+)',\s*(\d+),\s*(NULL|\d+)\)")]
    private static partial Regex ValuesRow();
}
