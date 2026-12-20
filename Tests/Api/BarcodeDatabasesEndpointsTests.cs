using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BusinessLogic.Dtos.Auth;
using BusinessLogic.Dtos.BarcodeDatabase;
using Tests.Database;

namespace Tests.Api;

/// <summary>The real API: the routes, the sign-in requirement and the file download.</summary>
public class BarcodeDatabasesEndpointsTests : DatabaseTest
{
    private static readonly DateTimeOffset Built = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private readonly string _directory = Directory.CreateTempSubdirectory("barcode-dbs").FullName;
    private readonly byte[] _file = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public BarcodeDatabasesEndpointsTests(PostgresFixture database)
        : base(database)
    {
        File.WriteAllBytes(Path.Combine(_directory, "HU.db"), _file);
        _factory = new ApiFactory(
            database.ConnectionString,
            new Dictionary<string, string?> { ["BarcodeDatabases:Directory"] = _directory }
        );
        _client = _factory.CreateClient();
    }

    public override async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        Directory.Delete(_directory, recursive: true);
    }

    private async Task AddRowAsync(string code, int count)
    {
        await using var db = Database.CreateDbContext();
        db.BarcodeDatabases.Add(
            new()
            {
                Code = code,
                ProductCount = count,
                SizeBytes = 200,
                UpdatedAt = Built,
            }
        );
        await db.SaveChangesAsync();
    }

    private async Task SignInAsync()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = $"{Guid.NewGuid():N}@example.com",
                password = "correct-horse",
                displayName = "Anna",
            }
        );
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.AccessToken
        );
    }

    [Theory]
    [InlineData("/api/barcode-databases")]
    [InlineData("/api/barcode-databases/HU/download")]
    public async Task WithoutAToken_Returns401(string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(url)).StatusCode);

    [Fact]
    public async Task List_ReturnsTheRecordedFiguresOfTheCountriesThatHaveAFile()
    {
        await AddRowAsync("HU", 482_013);
        await AddRowAsync("AT", 10); // recorded, but its file is gone
        await SignInAsync();

        var list = await _client.GetFromJsonAsync<List<BarcodeDatabaseResponse>>(
            "/api/barcode-databases"
        );

        var hungary = Assert.Single(list!);
        Assert.Equal(
            ("HU", "Hungary", (long)_file.Length, 482_013, Built),
            (hungary.Code, hungary.Name, hungary.SizeBytes, hungary.ProductCount, hungary.UpdatedAt)
        );
    }

    [Fact]
    public async Task Download_SendsTheFileWithItsLength()
    {
        await SignInAsync();

        var response = await _client.GetAsync("/api/barcode-databases/HU/download");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(200, response.Content.Headers.ContentLength);
        Assert.Equal(_file, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Download_CanResumeWithARange()
    {
        await SignInAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/barcode-databases/HU/download");
        request.Headers.Range = new RangeHeaderValue(150, null);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal(_file[150..], await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("AT")] // no file
    [InlineData("hu")]
    [InlineData("US")]
    public async Task Download_ForAnythingElse_Returns404(string code)
    {
        await SignInAsync();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await _client.GetAsync($"/api/barcode-databases/{code}/download")).StatusCode
        );
    }
}
