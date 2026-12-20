using BusinessLogic.Constants;
using Microsoft.Data.Sqlite;

namespace BarcodeDbBuilder;

/// <summary>
/// Reads the Open Food Facts JSONL dump once and writes one SQLite file per country: the table the app opens
/// read-only (<c>products(code, name, quantity, product_type)</c>). The type is a product type's name, not its id:
/// ids differ between databases, names don't. Each file is written as
/// <c>XX.db.tmp</c> and renamed when done, so the API never serves a half built one.
/// </summary>
public static class DatabaseBuilder
{
    /// <param name="lines">The dump, one JSON product per line.</param>
    /// <param name="countryCodes">ISO codes from <see cref="BarcodeCountries"/>.</param>
    /// <param name="limit">Stop after this many lines (for a quick test run).</param>
    /// <returns>Products written per country code.</returns>
    public static async Task<IReadOnlyDictionary<string, int>> BuildAsync(
        TextReader lines,
        string outputDirectory,
        IReadOnlyCollection<string> countryCodes,
        long? limit = null,
        TextWriter? log = null
    )
    {
        Directory.CreateDirectory(outputDirectory);
        var codeByTag = countryCodes.ToDictionary(c =>
            BarcodeCountries.OpenFoodFactsTag(BarcodeCountries.Names[c])
        );
        var outputs = new Dictionary<string, Output>();
        try
        {
            foreach (var code in countryCodes)
                outputs[code] = Output.Create(outputDirectory, code);

            long read = 0;
            while (await lines.ReadLineAsync() is { } line && (limit is null || read < limit))
            {
                read++;
                if (read % 200_000 == 0)
                    log?.WriteLine(
                        $"{read:N0} lines, {outputs.Values.Sum(o => o.Count):N0} products kept"
                    );

                var product = OpenFoodFactsParser.Parse(line);
                if (product is null)
                    continue;

                string? typeName = null;
                var typed = false;
                foreach (var tag in product.CountryTags)
                    if (codeByTag.TryGetValue(tag, out var code))
                    {
                        if (!typed)
                            (typeName, typed) = (
                                OpenFoodFactsParser.TypeNameFor(product.CategoryTags),
                                true
                            );
                        outputs[code].Add(product, typeName);
                    }
            }

            var counts = outputs.ToDictionary(o => o.Key, o => o.Value.Count);
            foreach (var output in outputs.Values)
                output.Finish();
            return counts;
        }
        finally
        {
            foreach (var output in outputs.Values)
                output.Dispose();
        }
    }

    private const string LicenseComment =
        "/* Contains information from Open Food Facts (https://world.openfoodfacts.org), made available under the "
        + "Open Database License (ODbL) 1.0, https://opendatacommons.org/licenses/odbl/1-0/. Individual contents are under "
        + "the Database Contents License, https://opendatacommons.org/licenses/dbcl/1-0/. Derived databases must be shared "
        + "under the same licence and keep this notice. The product_type values come from category-map.json and are part of "
        + "this derived database. */";

    private sealed class Output : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly SqliteTransaction _transaction;
        private readonly SqliteCommand _insert;
        private readonly string _temp;
        private readonly string _final;
        private bool _finished;

        public int Count { get; private set; }

        private Output(string temp, string final)
        {
            (_temp, _final) = (temp, final);
            File.Delete(temp);
            _connection = new SqliteConnection($"Data Source={temp};Pooling=False");
            _connection.Open();
            // A throwaway build file: speed over crash safety.
            Execute(
                "PRAGMA journal_mode=OFF; PRAGMA synchronous=OFF; PRAGMA locking_mode=EXCLUSIVE;"
            );
            // SQLite keeps the CREATE text verbatim in sqlite_master (page 1): the comment sits at the file's start.
            Execute(
                "CREATE TABLE products("
                    + LicenseComment
                    + " code TEXT PRIMARY KEY, name TEXT NOT NULL, quantity TEXT, product_type TEXT) WITHOUT ROWID"
            );
            _transaction = _connection.BeginTransaction();
            _insert = _connection.CreateCommand();
            _insert.Transaction = _transaction;
            _insert.CommandText =
                "INSERT OR IGNORE INTO products(code, name, quantity, product_type) VALUES ($c, $n, $q, $t)";
            foreach (var p in new[] { "$c", "$n", "$q", "$t" })
                _insert.Parameters.Add(new SqliteParameter(p, null));
        }

        public static Output Create(string directory, string code) =>
            new(Path.Combine(directory, code + ".db.tmp"), Path.Combine(directory, code + ".db"));

        public void Add(OffProduct product, string? typeName)
        {
            _insert.Parameters["$c"].Value = product.Code;
            _insert.Parameters["$n"].Value = product.Name;
            _insert.Parameters["$q"].Value =
                product.Quantity.Length == 0 ? DBNull.Value : product.Quantity;
            _insert.Parameters["$t"].Value = (object?)typeName ?? DBNull.Value;
            // 0 when the barcode is already in: a product is listed under several countries, not twice in one.
            Count += _insert.ExecuteNonQuery();
        }

        public void Finish()
        {
            // A country with no products gets no file, so the API never offers an empty database.
            // An older build's file goes too, or it would be served and registered as current.
            if (Count == 0)
            {
                File.Delete(_final);
                return;
            }
            _transaction.Commit();
            Execute("VACUUM");
            _connection.Close();
            File.Move(_temp, _final, overwrite: true);
            _finished = true;
        }

        private void Execute(string sql)
        {
            using var command = _connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        public void Dispose()
        {
            _insert.Dispose();
            _transaction.Dispose();
            _connection.Dispose();
            if (!_finished)
                File.Delete(_temp);
        }
    }
}
