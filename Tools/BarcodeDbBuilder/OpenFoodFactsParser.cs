using System.Reflection;
using System.Text.Json;

namespace BarcodeDbBuilder;

/// <summary>One product line of the Open Food Facts dump, reduced to what the app needs.</summary>
public record OffProduct(
    string Code,
    string Name,
    string Quantity,
    IReadOnlyList<string> CategoryTags,
    IReadOnlyList<string> CountryTags
);

public static class OpenFoodFactsParser
{
    private const int MaxTextLength = 200;

    /// <summary>
    /// Open Food Facts category tag to the name of a product type (FoodKeeper), where one is clearly right.
    /// Tags are not mapped when the type would often be wrong, so the user picks the type instead.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> CategoryMap = LoadCategoryMap();

    private static Dictionary<string, string> LoadCategoryMap()
    {
        using var stream =
            Assembly.GetExecutingAssembly().GetManifestResourceStream("category-map.json")
            ?? throw new InvalidOperationException(
                "The embedded resource 'category-map.json' is missing."
            );
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    /// <summary>
    /// Null for a line that cannot be used: not JSON, a code that is not 8 to 14 digits, or no name. Codes
    /// shorter than 13 digits (EAN-8, UPC-A) are zero padded to 13, which is how the app looks them up.
    /// </summary>
    public static OffProduct? Parse(string line)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return null;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;
            var code = Text(root, "code");
            // Many products only have the name in their own language.
            var name = Text(root, "product_name");
            if (name.Length == 0 && Text(root, "lang") is { Length: > 0 } lang)
                name = Text(root, "product_name_" + lang);
            // An EAN-13 stored as a GTIN-14 with a leading 0 is looked up as the EAN-13.
            if (code.Length == 14 && code[0] == '0')
                code = code[1..];
            if (code.Length is < 8 or > 14 || !code.All(char.IsAsciiDigit) || name.Length == 0)
                return null;

            return new OffProduct(
                code.PadLeft(13, '0'),
                name,
                Text(root, "quantity"),
                Tags(root, "categories_tags"),
                Tags(root, "countries_tags")
            );
        }
    }

    /// <summary>The product type name for the most specific mapped category (OFF lists general to specific).</summary>
    public static string? TypeNameFor(IReadOnlyList<string> categoryTags)
    {
        for (var i = categoryTags.Count - 1; i >= 0; i--)
            if (CategoryMap.TryGetValue(categoryTags[i], out var name))
                return name;
        return null;
    }

    private static string Text(JsonElement root, string property)
    {
        if (
            !root.TryGetProperty(property, out var value)
            || value.ValueKind != JsonValueKind.String
        )
            return string.Empty;
        var text = value.GetString()!.Trim();
        return text.Length > MaxTextLength ? text[..MaxTextLength] : text;
    }

    private static List<string> Tags(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? value
                .EnumerateArray()
                .Where(t => t.ValueKind == JsonValueKind.String)
                .Select(t => t.GetString()!)
                .ToList()
            : [];
}
