using System.Security.Claims;
using Api.RateLimiting;
using BusinessLogic.Dtos.Auth;
using BusinessLogic.Exceptions;
using BusinessLogic.Interfaces;
using FeatureHubHelper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(IAuthService authService, IFeatureFlags featureFlags) : ControllerBase
{
    // Email and password sign-up and sign-in can be switched off in FeatureHub, leaving only Google and Apple.
    private const string EmailLoginFeature = "emailLogin";

    [HttpPost(nameof(Register))]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<AuthResponse>> Register(
        RegisterRequest request,
        CancellationToken ct
    )
    {
        await EnsureEmailLoginEnabledAsync(request.Platform);
        return await authService.RegisterAsync(request, ct);
    }

    [HttpPost(nameof(Login))]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<AuthResponse>> Login(
        LoginRequest request,
        CancellationToken ct
    )
    {
        await EnsureEmailLoginEnabledAsync(request.Platform);
        return await authService.LoginAsync(request, ct);
    }

    /// <summary>Signs in with a Google or Apple ID token obtained by the app.</summary>
    [HttpPost(nameof(ExternalLogin))]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<AuthResponse>> ExternalLogin(
        ExternalLoginRequest request,
        CancellationToken ct
    ) => await authService.ExternalLoginAsync(request, ct);

    /// <summary>Returns the user the bearer token belongs to.</summary>
    [HttpGet(nameof(Me))]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
            return Unauthorized();

        return await authService.GetUserAsync(userId, ct);
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    // AppJwtBearerEvents makes sure sid is a GUID of a live session, so this can't fail behind [Authorize].
    private Guid CurrentSessionId => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sid)!);

    [HttpPut(nameof(DisplayName))]
    [Authorize]
    public async Task<ActionResult<UserDto>> DisplayName(
        ChangeDisplayNameRequest request,
        CancellationToken ct
    ) => await authService.ChangeDisplayNameAsync(CurrentUserId, request, ct);

    /// <summary>The user's notifications on/off switch, kept on the account so every device sees it.</summary>
    [HttpPut(nameof(NotificationsEnabled))]
    [Authorize]
    public async Task<ActionResult<UserDto>> NotificationsEnabled(
        SetNotificationsEnabledRequest request,
        CancellationToken ct
    ) => await authService.SetNotificationsEnabledAsync(CurrentUserId, request, ct);

    [HttpPut(nameof(Email))]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<UserDto>> Email(
        ChangeEmailRequest request,
        CancellationToken ct
    ) => await authService.ChangeEmailAsync(CurrentUserId, request, ct);

    [HttpPut(nameof(Password))]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Password(ChangePasswordRequest request, CancellationToken ct)
    {
        await authService.ChangePasswordAsync(CurrentUserId, CurrentSessionId, request, ct);
        return NoContent();
    }

    [HttpGet(nameof(Sessions))]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<SessionResponse>>> Sessions(
        CancellationToken ct
    ) => Ok(await authService.GetSessionsAsync(CurrentUserId, CurrentSessionId, ct));

    [HttpDelete("Sessions/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> LogoutSession(Guid id, CancellationToken ct)
    {
        await authService.LogoutSessionAsync(CurrentUserId, id, ct);
        return NoContent();
    }

    /// <summary>Permanently erases the signed-in user's account and signs out all their devices.</summary>
    [HttpDelete(nameof(Account))]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Account(DeleteAccountRequest request, CancellationToken ct)
    {
        await authService.DeleteAccountAsync(CurrentUserId, request, ct);
        return NoContent();
    }

    /// <summary>Gets a new access token (and refresh token) without signing in again.</summary>
    [HttpPost(nameof(Refresh))]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh(
        RefreshRequest request,
        CancellationToken ct
    ) => await authService.RefreshAsync(request, ct);

    /// <summary>Signs out this session: its access and refresh tokens stop working. Other sessions stay signed in.</summary>
    [HttpPost(nameof(Logout))]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sid), out var sessionId))
            return Unauthorized();

        await authService.LogoutAsync(sessionId, ct);
        return NoContent();
    }

    private async Task EnsureEmailLoginEnabledAsync(string? platform)
    {
        if (!await featureFlags.IsEnabledAsync(EmailLoginFeature, platform: platform))
        {
            throw new FeatureNotEnabledException(EmailLoginFeature);
        }
    }
}
