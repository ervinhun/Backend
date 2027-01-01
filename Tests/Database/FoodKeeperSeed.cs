using System.Text.Json;
using DataAccess;

namespace Tests.Database;

/// <summary>
/// The seed DbInitializer reads (DataAccess/Seed/foodkeeper.json), for tests that check against it
/// instead of repeating its numbers, so editing the seed doesn't break them.
/// </summary>
public static class FoodKeeperSeed
{
    public static IReadOnlyList<SeedCategory> Categories { get; } = Load();

    public static SeedType Find(string category, string name) =>
        Categories.Single(c => c.Name == category).Types.Single(t => t.Name == name);

    public static int TypeCount(string category) =>
        Categories.Single(c => c.Name == category).Types.Count;

    private static List<SeedCategory> Load()
    {
        using var stream =
            typeof(DbInitializer).Assembly.GetManifestResourceStream("foodkeeper.json")
            ?? throw new InvalidOperationException("foodkeeper.json is not embedded in DataAccess.");
        return JsonSerializer.Deserialize<List<SeedCategory>>(stream, JsonSerializerOptions.Web)
            ?? [];
    }

    public sealed record SeedCategory(string Name, List<SeedType> Types);

    public sealed record SeedType(string Name, int? PantryDays, int? FridgeDays, int? FreezerDays);
}
