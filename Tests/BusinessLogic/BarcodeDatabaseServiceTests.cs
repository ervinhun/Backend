using BusinessLogic.Exceptions;
using BusinessLogic.Options;
using BusinessLogic.Services;
using DataAccess.Entities;
using Microsoft.Extensions.Options;
using Tests.Fakes;

namespace Tests.BusinessLogic;

public class BarcodeDatabaseServiceTests : IDisposable
{
    private static readonly DateTimeOffset Built = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private readonly string _directory = Directory.CreateTempSubdirectory("barcode-dbs").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static BarcodeDatabase Row(string code, int count = 1, long size = 10) =>
        new()
        {
            Code = code,
            ProductCount = count,
            SizeBytes = size,
            UpdatedAt = Built,
        };

    private BarcodeDatabaseService Service(
        string? directory = null,
        params BarcodeDatabase[] rows
    ) =>
        new(
            new FakeBarcodeDatabaseRepository(rows),
            Options.Create(new BarcodeDatabaseOptions { Directory = directory ?? _directory })
        );

    private void WriteFile(string name) =>
        File.WriteAllBytes(Path.Combine(_directory, name), new byte[10]);

    [Fact]
    public async Task List_ReturnsTheRecordedFigures_ByCountryName()
    {
        WriteFile("HU.db");
        WriteFile("AT.db");

        var list = await Service(rows: [Row("HU", 500, 100), Row("AT", 40, 50)]).ListAsync();

        Assert.Equal(["Austria", "Hungary"], list.Select(c => c.Name));
        var hungary = list[1];
        Assert.Equal(
            ("HU", 500, 100L, Built),
            (hungary.Code, hungary.ProductCount, hungary.SizeBytes, hungary.UpdatedAt)
        );
    }

    [Fact]
    public async Task List_LeavesOutRowsWithoutAFileAndUnknownCountries()
    {
        WriteFile("HU.db");
        WriteFile("US.db");

        var list = await Service(rows: [Row("HU"), Row("AT"), Row("US")]).ListAsync();

        Assert.Equal(["HU"], list.Select(c => c.Code));
    }

    [Fact]
    public async Task List_WithoutAnyRows_IsEmpty() => Assert.Empty(await Service().ListAsync());

    [Fact]
    public void GetPath_ReturnsTheFile()
    {
        WriteFile("HU.db");

        Assert.Equal(Path.Combine(_directory, "HU.db"), Service().GetPath("HU"));
    }

    [Fact]
    public void GetPath_WithARelativeDirectory_IsStillAbsolute()
    {
        // PhysicalFile throws for a path that isn't rooted, which would make every download a 500.
        var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), _directory);
        WriteFile("HU.db");

        Assert.True(Path.IsPathRooted(Service(relative).GetPath("HU")));
    }

    [Theory]
    [InlineData("AT")] // known, but no file
    [InlineData("hu")] // codes are upper case
    [InlineData("US")] // not a country we build for
    [InlineData("../HU")]
    [InlineData("")]
    public void GetPath_AnythingElse_IsNotFound(string code)
    {
        WriteFile("HU.db");

        Assert.Throws<NotFoundException>(() => Service().GetPath(code));
    }
}
