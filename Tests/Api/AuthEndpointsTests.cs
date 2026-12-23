using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BusinessLogic.Dtos.Auth;
using BusinessLogic.Dtos.Fridge;
using BusinessLogic.Interfaces;
using DataAccess;
using DataAccess.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tests.Database;
using Tests.Fakes;

namespace Tests.Api;

public class AuthEndpointsTests : DatabaseTest
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public AuthEndpointsTests(PostgresFixture database)
        : base(database)
    {
        // Google and Apple sign-in accept tokens from the fake instead of calling the providers.
        _factory = new ApiFactory(database.ConnectionString).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.Replace(
                    ServiceDescriptor.Singleton<
                        IExternalTokenValidator,
                        FakeExternalTokenValidator
                    >()
                )
            )
        );
        _client = _factory.CreateClient();
    }

    public override async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static object RegisterBody(string email) =>
        new
        {
            email,
            password = "correct-horse",
            displayName = "Anna",
        };

    [Fact]
    public async Task Register_Then_Login_Then_Me()
    {
        var email = $"{Guid.NewGuid():N}@example.com";

        var register = await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email));
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var login = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = "correct-horse" }
        );
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();

        var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth!.AccessToken
        );
        var me = await _client.SendAsync(meRequest);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<UserDto>();
        Assert.Equal(email, user!.Email);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email));

        var second = await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_InvalidBody_Returns400()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = "not-an-email",
                password = "short",
                displayName = "",
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email));

        var response = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = "wrong-password" }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-jwt")]
    public async Task Me_WithoutValidToken_Returns401(string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_AfterUserSoftDeleted_Returns401()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var register = await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email));
        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db
                .Users.Where(u => u.Email == email)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.DeletedAt, DateTimeOffset.UtcNow));
        }

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpStatusCode> SendAsync(HttpMethod method, string url, string? token)
    {
        var request = new HttpRequestMessage(method, url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await _client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task Logout_SignsOutOnlyThatSession()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var phone = await (
            await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email))
        ).Content.ReadFromJsonAsync<AuthResponse>();
        var tablet = await (
            await _client.PostAsJsonAsync(
                "/api/auth/login",
                new { email, password = "correct-horse" }
            )
        ).Content.ReadFromJsonAsync<AuthResponse>();

        Assert.Equal(
            HttpStatusCode.NoContent,
            await SendAsync(HttpMethod.Post, "/api/auth/logout", phone!.AccessToken)
        );

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Get, "/api/auth/me", phone.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Post, "/api/auth/logout", phone.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", tablet!.AccessToken)
        );
    }

    [Fact]
    public async Task Logout_WithoutToken_Returns401()
    {
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Post, "/api/auth/logout", null)
        );
    }

    [Fact]
    public async Task Refresh_GivesWorkingTokens_AndOldRefreshTokenStopsWorking()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var first = await (
            await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email))
        ).Content.ReadFromJsonAsync<AuthResponse>();

        var refresh = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new { refreshToken = first!.RefreshToken }
        );
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var second = await refresh.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", second!.AccessToken)
        );
        var reused = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new { refreshToken = first.RefreshToken }
        );
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
    }

    [Fact]
    public async Task Logout_AlsoEndsRefreshTokens()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var auth = await (
            await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email))
        ).Content.ReadFromJsonAsync<AuthResponse>();

        Assert.Equal(
            HttpStatusCode.NoContent,
            await SendAsync(HttpMethod.Post, "/api/auth/logout", auth!.AccessToken)
        );

        var refresh = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new { refreshToken = auth.RefreshToken }
        );
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    private async Task<HttpResponseMessage> SendJsonAsync(
        HttpMethod method,
        string url,
        string token,
        object? body = null
    )
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private async Task<AuthResponse> RegisterAsync(string email) =>
        (
            await (
                await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email))
            ).Content.ReadFromJsonAsync<AuthResponse>()
        )!;

    [Fact]
    public async Task ChangeDisplayName_ReturnsUpdatedUser()
    {
        var auth = await RegisterAsync($"{Guid.NewGuid():N}@example.com");

        var response = await SendJsonAsync(
            HttpMethod.Put,
            "/api/auth/displayname",
            auth.AccessToken,
            new { displayName = "Bea" }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<UserDto>();
        Assert.Equal("Bea", user!.DisplayName);
        Assert.Equal("password", user.AuthProvider);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/displayname",
                    auth.AccessToken,
                    new { displayName = "" }
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task NotificationsEnabled_IsSavedOnTheAccount_AndSeenFromAnotherDevice()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var phone = await RegisterAsync(email);
        Assert.True(phone.User.NotificationsEnabled);

        var off = await SendJsonAsync(
            HttpMethod.Put,
            "/api/auth/notificationsenabled",
            phone.AccessToken,
            new { enabled = false }
        );
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False((await off.Content.ReadFromJsonAsync<UserDto>())!.NotificationsEnabled);

        var tablet = (
            await (
                await _client.PostAsJsonAsync(
                    "/api/auth/login",
                    new { email, password = "correct-horse" }
                )
            ).Content.ReadFromJsonAsync<AuthResponse>()
        )!;
        Assert.False(tablet.User.NotificationsEnabled);

        await SendJsonAsync(
            HttpMethod.Put,
            "/api/auth/notificationsenabled",
            tablet.AccessToken,
            new { enabled = true }
        );
        var me = await (
            await SendJsonAsync(HttpMethod.Get, "/api/auth/me", phone.AccessToken)
        ).Content.ReadFromJsonAsync<UserDto>();
        Assert.True(me!.NotificationsEnabled);
    }

    [Fact]
    public async Task NotificationsEnabled_MissingBody_Is400_WithoutToken_Is401()
    {
        var auth = await RegisterAsync($"{Guid.NewGuid():N}@example.com");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/notificationsenabled",
                    auth.AccessToken,
                    new { }
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Put, "/api/auth/notificationsenabled", null)
        );
    }

    [Fact]
    public async Task ChangeEmail_LoginWorksWithNewEmail_TakenEmailIs409_WrongPasswordIs403()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var other = $"{Guid.NewGuid():N}@example.com";
        var auth = await RegisterAsync(email);
        await RegisterAsync(other);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/email",
                    auth.AccessToken,
                    new
                    {
                        email = $"{Guid.NewGuid():N}@example.com",
                        currentPassword = "wrong-password",
                    }
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/email",
                    auth.AccessToken,
                    new { email = other, currentPassword = "correct-horse" }
                )
            ).StatusCode
        );

        var changed = $"{Guid.NewGuid():N}@example.com";
        Assert.Equal(
            HttpStatusCode.OK,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/email",
                    auth.AccessToken,
                    new { email = changed, currentPassword = "correct-horse" }
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.OK,
            (
                await _client.PostAsJsonAsync(
                    "/api/auth/login",
                    new { email = changed, password = "correct-horse" }
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task ChangePassword_KeepsThisSession_SignsOutOthers()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var phone = await RegisterAsync(email);
        var tablet = (
            await (
                await _client.PostAsJsonAsync(
                    "/api/auth/login",
                    new { email, password = "correct-horse" }
                )
            ).Content.ReadFromJsonAsync<AuthResponse>()
        )!;

        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/password",
                    phone.AccessToken,
                    new { currentPassword = "correct-horse", newPassword = "battery-staple" }
                )
            ).StatusCode
        );

        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", phone.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Get, "/api/auth/me", tablet.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.OK,
            (
                await _client.PostAsJsonAsync(
                    "/api/auth/login",
                    new { email, password = "battery-staple" }
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task DeleteAccount_NeedsTheWordAndThePassword()
    {
        var auth = await RegisterAsync($"{Guid.NewGuid():N}@example.com");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (
                await SendJsonAsync(
                    HttpMethod.Delete,
                    "/api/auth/account",
                    auth.AccessToken,
                    new { confirmation = "delete me", currentPassword = "correct-horse" }
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await SendJsonAsync(
                    HttpMethod.Delete,
                    "/api/auth/account",
                    auth.AccessToken,
                    new { confirmation = "DELETE", currentPassword = "wrong-password" }
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", auth.AccessToken)
        );
    }

    [Fact]
    public async Task DeleteAccount_ErasesIt_SignsOutAndFreesTheEmail()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var auth = await RegisterAsync(email);
        var fridge = await SendJsonAsync(
            HttpMethod.Post,
            "/api/fridges",
            auth.AccessToken,
            new { name = "Home" }
        );
        Assert.Equal(HttpStatusCode.Created, fridge.StatusCode);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await SendJsonAsync(
                    HttpMethod.Delete,
                    "/api/auth/account",
                    auth.AccessToken,
                    new { confirmation = "DELETE", currentPassword = "correct-horse" }
                )
            ).StatusCode
        );

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Get, "/api/auth/me", auth.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await _client.PostAsJsonAsync(
                    "/api/auth/login",
                    new { email, password = "correct-horse" }
                )
            ).StatusCode
        );
        // The old address is free again.
        Assert.Equal(
            HttpStatusCode.OK,
            (await _client.PostAsJsonAsync("/api/auth/register", RegisterBody(email))).StatusCode
        );
    }

    [Fact]
    public async Task DeleteAccount_OwnerOfASharedFridgeIs409_MemberJustLeaves()
    {
        var owner = await RegisterAsync($"{Guid.NewGuid():N}@example.com");
        var guest = await RegisterAsync($"{Guid.NewGuid():N}@example.com");
        var fridge = (
            await (
                await SendJsonAsync(
                    HttpMethod.Post,
                    "/api/fridges",
                    owner.AccessToken,
                    new { name = "Home" }
                )
            ).Content.ReadFromJsonAsync<FridgeResponse>()
        )!;
        Assert.Equal(
            HttpStatusCode.OK,
            (
                await SendJsonAsync(
                    HttpMethod.Post,
                    "/api/fridges/join",
                    guest.AccessToken,
                    new { inviteCode = fridge.InviteCode }
                )
            ).StatusCode
        );

        var body = new { confirmation = "DELETE", currentPassword = "correct-horse" };
        Assert.Equal(
            HttpStatusCode.Conflict,
            (
                await SendJsonAsync(HttpMethod.Delete, "/api/auth/account", owner.AccessToken, body)
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", owner.AccessToken)
        );

        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await SendJsonAsync(HttpMethod.Delete, "/api/auth/account", guest.AccessToken, body)
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, $"/api/fridges/{fridge.Id}", owner.AccessToken)
        );
    }

    [Fact]
    public async Task ExternalAccount_CannotChangeEmailOrPassword()
    {
        var signIn = await _client.PostAsJsonAsync(
            "/api/auth/externallogin",
            new
            {
                provider = "google",
                idToken = IssueGoogleToken($"{Guid.NewGuid():N}@example.com"),
            }
        );
        var auth = (await signIn.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("google", auth.User.AuthProvider);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/password",
                    auth.AccessToken,
                    new { currentPassword = "x", newPassword = "battery-staple" }
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await SendJsonAsync(
                    HttpMethod.Put,
                    "/api/auth/email",
                    auth.AccessToken,
                    new { email = $"{Guid.NewGuid():N}@example.com", currentPassword = "x" }
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Sessions_ListThem_AndLogOutAnotherDevice()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var phone = await RegisterAsync(email);
        var tablet = (
            await (
                await _client.PostAsJsonAsync(
                    "/api/auth/login",
                    new
                    {
                        email,
                        password = "correct-horse",
                        phoneModel = "iPad",
                        platform = "ios",
                    }
                )
            ).Content.ReadFromJsonAsync<AuthResponse>()
        )!;

        var list = (
            await (
                await SendJsonAsync(HttpMethod.Get, "/api/auth/sessions", phone.AccessToken)
            ).Content.ReadFromJsonAsync<List<SessionResponse>>()
        )!;
        Assert.Equal(2, list.Count);
        Assert.Single(list, s => s.IsCurrent);
        var ipad = Assert.Single(list, s => s.DeviceName == "iPad");
        Assert.Equal("ios", ipad.Platform);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await SendJsonAsync(
                    HttpMethod.Delete,
                    $"/api/auth/sessions/{ipad.Id}",
                    phone.AccessToken
                )
            ).StatusCode
        );

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await SendAsync(HttpMethod.Get, "/api/auth/me", tablet.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", phone.AccessToken)
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await SendJsonAsync(
                    HttpMethod.Delete,
                    $"/api/auth/sessions/{ipad.Id}",
                    phone.AccessToken
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Sessions_OfAnotherUser_Cannot_BeLoggedOut()
    {
        var anna = await RegisterAsync($"{Guid.NewGuid():N}@example.com");
        var bob = await RegisterAsync($"{Guid.NewGuid():N}@example.com");
        var bobSession = (
            await (
                await SendJsonAsync(HttpMethod.Get, "/api/auth/sessions", bob.AccessToken)
            ).Content.ReadFromJsonAsync<List<SessionResponse>>()
        )!.Single();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await SendJsonAsync(
                    HttpMethod.Delete,
                    $"/api/auth/sessions/{bobSession.Id}",
                    anna.AccessToken
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.OK,
            await SendAsync(HttpMethod.Get, "/api/auth/me", bob.AccessToken)
        );
    }

    private string IssueGoogleToken(string email)
    {
        var external = (FakeExternalTokenValidator)
            _factory.Services.GetRequiredService<IExternalTokenValidator>();
        return external.Issue(
            new ExternalIdentity(
                AuthProviders.Google,
                Guid.NewGuid().ToString(),
                email,
                true,
                "Anna"
            )
        );
    }

    [Fact]
    public async Task External_SignIn_Then_Me()
    {
        var email = $"{Guid.NewGuid():N}@example.com";

        var signIn = await _client.PostAsJsonAsync(
            "/api/auth/externallogin",
            new
            {
                provider = "google",
                idToken = IssueGoogleToken(email),
                displayName = "Anna",
            }
        );
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var auth = await signIn.Content.ReadFromJsonAsync<AuthResponse>();

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        var me = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(email, (await me.Content.ReadFromJsonAsync<UserDto>())!.Email);
    }

    [Theory]
    [InlineData("facebook", "token")]
    [InlineData("google", "")]
    public async Task External_InvalidBody_Returns400(string provider, string idToken)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/externallogin",
            new { provider, idToken }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task External_ForgedToken_Returns401()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/externallogin",
            new { provider = "google", idToken = "forged" }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task External_SignIn_ReturnsRefreshToken_ThatWorks()
    {
        var idToken = IssueGoogleToken($"{Guid.NewGuid():N}@example.com");
        var auth = await (
            await _client.PostAsJsonAsync(
                "/api/auth/externallogin",
                new { provider = "google", idToken }
            )
        ).Content.ReadFromJsonAsync<AuthResponse>();

        var refresh = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new { refreshToken = auth!.RefreshToken }
        );

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }
}
