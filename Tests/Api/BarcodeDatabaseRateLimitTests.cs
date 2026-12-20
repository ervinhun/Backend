using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BusinessLogic.Dtos.Auth;
using Tests.Database;

namespace Tests.Api;

public class BarcodeDatabaseRateLimitTests : DatabaseTest
{
    private const int UserLimit = 2;
    private const int IpLimit = 3;

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public BarcodeDatabaseRateLimitTests(PostgresFixture database)
        : base(database)
    {
        _factory = new ApiFactory(
            database.ConnectionString,
            new Dictionary<string, string?>
            {
                ["RateLimiting:BarcodeDatabase:PermitLimit"] = UserLimit.ToString(),
                ["RateLimiting:BarcodeDatabase:IpPermitLimit"] = IpLimit.ToString(),
                ["RateLimiting:BarcodeDatabase:WindowSeconds"] = "60",
            }
        );
        _client = _factory.CreateClient();
    }

    public override async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<HttpResponseMessage> ListAsync(AuthResponse user)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/barcode-databases");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        return await _client.SendAsync(request);
    }

    private async Task<AuthResponse> RegisterAsync()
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
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    [Fact]
    public async Task OneUser_IsLimited()
    {
        var anna = await RegisterAsync();

        for (var i = 0; i < UserLimit; i++)
            Assert.Equal(HttpStatusCode.OK, (await ListAsync(anna)).StatusCode);

        var rejected = await ListAsync(anna);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.RetryAfter is not null);
    }

    [Fact]
    public async Task RequestsWithoutAToken_DoNotUseUpTheIpBudget()
    {
        var anna = await RegisterAsync();
        for (var i = 0; i < IpLimit + 2; i++)
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await _client.GetAsync("/api/barcode-databases")).StatusCode
            );

        Assert.Equal(HttpStatusCode.OK, (await ListAsync(anna)).StatusCode);
    }

    [Fact]
    public async Task ManyAccountsOnOneIp_ShareAnIpLimit()
    {
        var users = new[]
        {
            await RegisterAsync(),
            await RegisterAsync(),
            await RegisterAsync(),
            await RegisterAsync(),
        };

        var statuses = new List<HttpStatusCode>();
        foreach (var user in users)
            statuses.Add((await ListAsync(user)).StatusCode);

        // Each user is far below their own limit, but the IP's budget runs out.
        Assert.Equal(IpLimit, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses.Last());
    }
}
