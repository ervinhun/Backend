using System.Text;
using System.Text.Json;
using BarcodeDbBuilder;
using DataAccess;
using Microsoft.Data.Sqlite;

namespace Tests.BusinessLogic;

public class BarcodeDbBuilderTests : IDisposable
{
    private readonly string _out = Directory.CreateTempSubdirectory("barcode-build").FullName;

    public void Dispose() => Directory.Delete(_out, recursive: true);

    private static string Line(
        string code,
        string? name,
        string[] countries,
        string? quantity = null,
        string[]? categories = null
    ) =>
        JsonSerializer.Serialize(
            new Dictionary<string, object?>
            {
                ["code"] = code,
                ["product_name"] = name,
                ["quantity"] = quantity,
                ["categories_tags"] = categories ?? [],
                ["countries_tags"] = countries,
            }
        );

    private static List<string[]> Rows(string path)
    {
        using var connection = new SqliteConnection(
            $"Data Source={path};Mode=ReadOnly;Pooling=False"
        );
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT code, name, quantity, product_type FROM products ORDER BY code";
        using var reader = command.ExecuteReader();
        var rows = new List<string[]>();
        while (reader.Read())
            rows.Add(
                Enumerable
                    .Range(0, 4)
                    .Select(i => reader.IsDBNull(i) ? "<null>" : reader.GetString(i))
                    .ToArray()
            );
        return rows;
    }

    [Fact]
    public void Parse_PadsShortCodesTo13Digits()
    {
        var product = OpenFoodFactsParser.Parse(Line("12345678", "Milk", ["en:hungary"], "1 l"));

        Assert.Equal("0000012345678", product!.Code);
        Assert.Equal("1 l", product.Quantity);
    }

    [Theory]
    [InlineData("1234567")] // too short
    [InlineData("123456789012345")] // too long
    [InlineData("12345678ABCDE")]
    public void Parse_SkipsBadCodes(string code) =>
        Assert.Null(OpenFoodFactsParser.Parse(Line(code, "Milk", ["en:hungary"])));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Parse_SkipsProductsWithoutAName(string? name) =>
        Assert.Null(OpenFoodFactsParser.Parse(Line("5449000000996", name, ["en:hungary"])));

    [Fact]
    public void Parse_FallsBackToTheNameInTheProductsLanguage()
    {
        var line =
            "{\"code\":\"5449000000996\",\"product_name\":\"\",\"lang\":\"hu\",\"product_name_hu\":\"Tej\"}";

        Assert.Equal("Tej", OpenFoodFactsParser.Parse(line)!.Name);
    }

    [Fact]
    public void Parse_DropsTheLeadingZeroOfAGtin14()
    {
        var product = OpenFoodFactsParser.Parse(Line("05449000000996", "Cola", ["en:hungary"]));

        Assert.Equal("5449000000996", product!.Code);
    }

    [Fact]
    public void Parse_SkipsALineThatIsNotJson() =>
        Assert.Null(OpenFoodFactsParser.Parse("{ not json"));

    [Theory]
    [InlineData("[]")]
    [InlineData("5")]
    [InlineData("\"text\"")]
    public void Parse_SkipsJsonThatIsNotAnObject(string line) =>
        Assert.Null(OpenFoodFactsParser.Parse(line));

    [Fact]
    public async Task Build_RemovesTheOldFileOfACountryThatHasNoProductsNow()
    {
        var old = Path.Combine(_out, "DE.db");
        File.WriteAllText(old, "last month");

        await DatabaseBuilder.BuildAsync(
            new StringReader(Line("5449000000996", "Milk", ["en:hungary"])),
            _out,
            ["HU", "DE"]
        );

        Assert.False(File.Exists(old));
    }

    [Fact]
    public async Task Build_PutsTheLicenceNoticeAtTheStartOfTheFile()
    {
        await DatabaseBuilder.BuildAsync(
            new StringReader(Line("5449000000996", "Milk", ["en:hungary"])),
            _out,
            ["HU"]
        );

        // The comment lives in the schema text on page 1, so it is within the first 4 KiB.
        var head = Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(_out, "HU.db")), 0, 4096);
        Assert.Contains("Open Database License", head);
        Assert.Contains("category-map.json", head);
    }

    [Fact]
    public void TypeNameFor_UsesTheMostSpecificMappedTag()
    {
        // Open Food Facts lists general to specific; "en:cheeses" itself is not mapped.
        Assert.Equal(
            "Cream cheese",
            OpenFoodFactsParser.TypeNameFor(["en:dairies", "en:cheeses", "en:cream-cheeses"])
        );
        Assert.Null(OpenFoodFactsParser.TypeNameFor(["en:snacks", "en:plant-based-milks"]));
    }

    [Fact]
    public void CategoryMap_OnlyNamesRealProductTypes()
    {
        using var stream = typeof(DbInitializer).Assembly.GetManifestResourceStream(
            "foodkeeper.json"
        )!;
        var names = JsonDocument
            .Parse(stream)
            .RootElement.EnumerateArray()
            .SelectMany(c => c.GetProperty("types").EnumerateArray())
            .Select(t => t.GetProperty("name").GetString()!)
            .ToHashSet();

        Assert.All(OpenFoodFactsParser.CategoryMap.Values, n => Assert.Contains(n, names));
    }

    [Fact]
    public async Task Build_WritesOneFilePerCountryWithItsProducts()
    {
        var lines = string.Join(
            '\n',
            Line("5449000000996", "Milk", ["en:hungary"], "1 l", ["en:dairies", "en:milks"]),
            Line("4000000000001", "Shared", ["en:hungary", "en:austria"]),
            Line("4000000000001", "Duplicate", ["en:hungary"]),
            Line("0123456789012", "American", ["en:united-states"]),
            Line("1111111111111", null, ["en:austria"]),
            "garbage"
        );

        var counts = await DatabaseBuilder.BuildAsync(
            new StringReader(lines),
            _out,
            ["HU", "AT", "DE"]
        );

        Assert.Equal(2, counts["HU"]);
        Assert.Equal(1, counts["AT"]);
        Assert.Equal(0, counts["DE"]);
        Assert.Equal(
            [
                ["4000000000001", "Shared", "<null>", "<null>"],
                ["5449000000996", "Milk", "1 l", "Milk (plain or flavored)"],
            ],
            Rows(Path.Combine(_out, "HU.db"))
        );
        // No half built files stay behind, and a country without products gets no file to offer.
        Assert.Empty(Directory.GetFiles(_out, "*.tmp"));
        Assert.False(File.Exists(Path.Combine(_out, "DE.db")));
    }

    [Fact]
    public async Task Build_StopsAtTheLimit()
    {
        var lines = string.Join(
            '\n',
            Line("4000000000001", "One", ["en:hungary"]),
            Line("4000000000002", "Two", ["en:hungary"])
        );

        var counts = await DatabaseBuilder.BuildAsync(
            new StringReader(lines),
            _out,
            ["HU"],
            limit: 1
        );

        Assert.Equal(1, counts["HU"]);
    }
}
