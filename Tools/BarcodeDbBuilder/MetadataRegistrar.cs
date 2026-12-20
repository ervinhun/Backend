using Microsoft.Data.Sqlite;
using Npgsql;

namespace BarcodeDbBuilder;

/// <summary>
/// Records each built country file in the <c>barcode_databases</c> table (db/migrations/V20), which is what
/// <c>GET /api/barcode-databases</c> lists: product count, size and when the file was built.
/// </summary>
public static class MetadataRegistrar
{
    /// <summary>
    /// Upserts a row for every <c>XX.db</c> of <paramref name="codes"/> that exists in <paramref name="directory"/>.
    /// Reads the figures from the files, so it also works for files built earlier.
    /// </summary>
    /// <returns>The codes registered.</returns>
    public static async Task<IReadOnlyList<string>> RegisterAsync(
        string connectionString,
        string directory,
        IEnumerable<string> codes
    )
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        var registered = new List<string>();
        foreach (var code in codes)
        {
            var path = Path.Combine(directory, code + ".db");
            if (!File.Exists(path))
                continue;

            await using var command = new NpgsqlCommand(
                """
                INSERT INTO barcode_databases (code, product_count, size_bytes, updated_at)
                VALUES (@code, @count, @size, @updated)
                ON CONFLICT (code) DO UPDATE SET
                    product_count = EXCLUDED.product_count,
                    size_bytes = EXCLUDED.size_bytes,
                    updated_at = EXCLUDED.updated_at
                """,
                connection
            );
            command.Parameters.AddWithValue("code", code);
            command.Parameters.AddWithValue("count", CountProducts(path));
            command.Parameters.AddWithValue("size", new FileInfo(path).Length);
            command.Parameters.AddWithValue(
                "updated",
                new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero)
            );
            await command.ExecuteNonQueryAsync();
            registered.Add(code);
        }
        return registered;
    }

    private static int CountProducts(string path)
    {
        using var connection = new SqliteConnection(
            $"Data Source={path};Mode=ReadOnly;Pooling=False"
        );
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM products";
        return Convert.ToInt32(command.ExecuteScalar());
    }
}
