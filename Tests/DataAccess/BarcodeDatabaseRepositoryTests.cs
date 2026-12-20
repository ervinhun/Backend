using BarcodeDbBuilder;
using DataAccess.Entities;
using DataAccess.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Tests.Database;

namespace Tests.DataAccess;

public class BarcodeDatabaseRepositoryTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly string _directory = Directory.CreateTempSubdirectory("barcode-dbs").FullName;

    public override Task DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    private void WriteDatabase(string code, int products)
    {
        var path = Path.Combine(_directory, code + ".db");
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            "CREATE TABLE products(code TEXT PRIMARY KEY, name TEXT NOT NULL) WITHOUT ROWID;";
        for (var i = 0; i < products; i++)
            command.CommandText += $"INSERT INTO products VALUES ('{i:D13}', 'P{i}');";
        command.ExecuteNonQuery();
    }

    private Task<IReadOnlyList<string>> RegisterAsync(params string[] codes) =>
        MetadataRegistrar.RegisterAsync(Database.ConnectionString, _directory, codes);

    private async Task<IReadOnlyList<BarcodeDatabase>> GetAllAsync() =>
        await new BarcodeDatabaseRepository(Database.CreateDbContext()).GetAllAsync();

    [Fact]
    public async Task Register_RecordsCountSizeAndBuildTime_ForTheFilesThatExist()
    {
        WriteDatabase("HU", 3);

        var registered = await RegisterAsync("HU", "AT");

        Assert.Equal(["HU"], registered);
        var row = Assert.Single(await GetAllAsync());
        Assert.Equal(("HU", 3), (row.Code, row.ProductCount));
        Assert.Equal(new FileInfo(Path.Combine(_directory, "HU.db")).Length, row.SizeBytes);
        // Postgres keeps microseconds; a file time has 100 ns.
        Assert.Equal(
            File.GetLastWriteTimeUtc(Path.Combine(_directory, "HU.db")),
            row.UpdatedAt.UtcDateTime,
            TimeSpan.FromMicroseconds(1)
        );
    }

    [Fact]
    public async Task Register_AgainReplacesTheRow()
    {
        WriteDatabase("HU", 2);
        await RegisterAsync("HU");
        File.Delete(Path.Combine(_directory, "HU.db"));
        WriteDatabase("HU", 5);

        await RegisterAsync("HU");

        Assert.Equal(5, Assert.Single(await GetAllAsync()).ProductCount);
    }

    [Fact]
    public async Task GetAll_IsOrderedByCode()
    {
        WriteDatabase("HU", 1);
        WriteDatabase("AT", 1);
        await RegisterAsync("HU", "AT");

        Assert.Equal(["AT", "HU"], (await GetAllAsync()).Select(d => d.Code));
    }

    [Fact]
    public async Task TheTableOnlyAcceptsUpperCaseCountryCodes()
    {
        await using var db = Database.CreateDbContext();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.Database.ExecuteSqlAsync(
                $"INSERT INTO barcode_databases (code, product_count, size_bytes) VALUES ('hu', 1, 1)"
            )
        );
    }
}
