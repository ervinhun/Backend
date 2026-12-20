using System.IO.Compression;
using BarcodeDbBuilder;
using BusinessLogic.Constants;

// Builds the per-country barcode databases the API serves (GET /api/barcode-databases) and records them in
// Postgres, which is what the API lists.
//
//   dotnet run --project Tools/BarcodeDbBuilder -c Release -- --out barcode-dbs --db "<connection string>" \
//       [--dump openfoodfacts-products.jsonl.gz] [--countries HU,AT] [--limit 100000]
//
// --db: the API's Postgres (default: env ConnectionStrings__DefaultConnection).
// --dump: build from the dump. Without it nothing is built: the files already in --out are only (re)registered.
// --countries: ISO codes, default every country in BarcodeCountries.
// --limit: a quick test run. Writes to "<out>-sample" and registers nothing, so it can't replace served files.

string[] flags = ["--out", "--db", "--dump", "--countries", "--limit"];
const string usage =
    "Usage: --out <directory> --db <connection string> [--dump <products.jsonl[.gz]>] [--countries HU,AT] [--limit N]";

// Strict: a flag without a value, or a typo, must not quietly turn a test run into a real build.
if (args.Length % 2 != 0 || args.Chunk(2).Any(p => !flags.Contains(p[0]) || p[1].StartsWith("--")))
{
    Console.Error.WriteLine(usage);
    return 1;
}
var options = new Dictionary<string, string>();
foreach (var pair in args.Chunk(2))
    options[pair[0]] = pair[1];
string? Option(string name) => options.GetValueOrDefault(name);

var db =
    Option("--db") ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
var dump = Option("--dump");
long? limit = null;
if (Option("--limit") is { } limitText)
{
    if (!long.TryParse(limitText, out var parsed) || parsed <= 0)
    {
        Console.Error.WriteLine($"--limit must be a positive whole number, not '{limitText}'.");
        return 1;
    }
    limit = parsed;
}
if (Option("--out") is not { } output || db is null)
{
    Console.Error.WriteLine(usage);
    return 1;
}
if (limit is not null)
    output = output.TrimEnd('/') + "-sample";

var countries =
    Option("--countries")
        ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? BarcodeCountries.Names.Keys.ToArray();
if (countries.FirstOrDefault(c => !BarcodeCountries.Names.ContainsKey(c)) is { } unknown)
{
    Console.Error.WriteLine(
        $"Unknown country code '{unknown}'. Known: {string.Join(' ', BarcodeCountries.Names.Keys)}"
    );
    return 1;
}

if (dump is not null)
{
    Stream file = File.OpenRead(dump);
    if (dump.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        file = new GZipStream(file, CompressionMode.Decompress);
    using var reader = new StreamReader(file);

    var counts = await DatabaseBuilder.BuildAsync(reader, output, countries, limit, Console.Out);
    foreach (var (code, count) in counts.OrderBy(c => c.Key))
        Console.WriteLine(
            $"{code} ({BarcodeCountries.Names[code]}): {count:N0} products{(count == 0 ? " (no file written)" : "")}"
        );
}

if (limit is not null)
{
    Console.WriteLine($"Sample run: files are in {output}, nothing registered.");
    return 0;
}

var registered = await MetadataRegistrar.RegisterAsync(db, output, countries);
Console.WriteLine($"Registered {registered.Count} databases: {string.Join(' ', registered)}");
return 0;
