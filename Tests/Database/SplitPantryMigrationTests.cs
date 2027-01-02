using DataAccess;
using DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace Tests.Database;

/// <summary>
/// V9 on a database from before the split: the fixture's database is already migrated, so the test puts a type and
/// an item back in Pantry, runs V9 again, and restores them.
/// </summary>
public class SplitPantryMigrationTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Migration = "V9__split_pantry_category.sql";
    private const string TypeName = "Tuna (canned)";

    [Fact]
    public async Task Migration_MovesSavedFoodOutOfPantry_WithItsType()
    {
        await using var db = Database.CreateDbContext();
        var pantry = await Category(db, "Pantry").SingleAsync();
        var canned = await Category(db, "Canned & Jarred").SingleAsync();
        var type = await db.ProductTypes.SingleAsync(t => t.Name == TypeName);
        try
        {
            await Category(db, "Pantry")
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.DeletedAt, (DateTimeOffset?)null));
            await MoveTypeAsync(db, pantry.Id);
            var item = await AddItemAsync(db, type.Id, pantry.Id);

            await db.Database.ExecuteSqlRawAsync(
                await File.ReadAllTextAsync(
                    Path.Combine(PostgresFixture.FindMigrationsDirectory(), Migration)
                )
            );

            var saved = await db.Items.AsNoTracking().SingleAsync(i => i.Id == item.Id);
            Assert.Equal(canned.Id, saved.CategoryId);
            Assert.NotNull((await Category(db, "Pantry").AsNoTracking().SingleAsync()).DeletedAt);
        }
        finally
        {
            await MoveTypeAsync(db, canned.Id);
            await Category(db, "Pantry")
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.DeletedAt, DateTimeOffset.UtcNow));
        }
    }

    private static IQueryable<ProductCategory> Category(AppDbContext db, string name) =>
        db.ProductCategories.IgnoreQueryFilters().Where(c => c.Name == name);

    private static Task MoveTypeAsync(AppDbContext db, Guid categoryId) =>
        db
            .ProductTypes.IgnoreQueryFilters()
            .Where(t => t.Name == TypeName)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoryId, categoryId));

    private static async Task<Item> AddItemAsync(AppDbContext db, Guid typeId, Guid categoryId)
    {
        var user = new User
        {
            Email = $"{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            DefaultDisplayName = "Anna",
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var fridge = new Fridge
        {
            Name = "Home",
            InviteCode = "CODE0001",
            CreatedByUserId = user.Id,
        };
        db.Fridges.Add(fridge);
        await db.SaveChangesAsync();
        var container = new Container
        {
            FridgeId = fridge.Id,
            Name = "Pantry",
            ContainerType = ContainerType.Pantry,
        };
        db.Containers.Add(container);
        await db.SaveChangesAsync();
        var item = new Item
        {
            ContainerId = container.Id,
            Name = "Tuna",
            AddedByUserId = user.Id,
            AddedAt = new DateOnly(2030, 1, 1),
            ExpiryDate = new DateOnly(2031, 1, 1),
            ProductTypeId = typeId,
            CategoryId = categoryId,
        };
        db.Items.Add(item);
        await db.SaveChangesAsync();
        return item;
    }
}
