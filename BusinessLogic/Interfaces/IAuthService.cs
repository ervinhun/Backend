using BusinessLogic.Dtos.Auth;

namespace BusinessLogic.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>
    /// Signs in with a verified Google or Apple ID token. Creates the account on first
    /// sign-in, or links the provider to an existing account with the same verified email.
    /// </summary>
    Task<AuthResponse> ExternalLoginAsync(
        ExternalLoginRequest request,
        CancellationToken ct = default
    );
    Task<UserDto> GetUserAsync(Guid userId, CancellationToken ct = default);

    Task<UserDto> ChangeDisplayNameAsync(
        Guid userId,
        ChangeDisplayNameRequest request,
        CancellationToken ct = default
    );

    Task<UserDto> SetNotificationsEnabledAsync(
        Guid userId,
        SetNotificationsEnabledRequest request,
        CancellationToken ct = default
    );

    /// <summary>Password accounts only; the current password must match.</summary>
    Task<UserDto> ChangeEmailAsync(
        Guid userId,
        ChangeEmailRequest request,
        CancellationToken ct = default
    );

    /// <summary>Password accounts only. Signs out every other session of the user.</summary>
    Task ChangePasswordAsync(
        Guid userId,
        Guid sessionId,
        ChangePasswordRequest request,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(
        Guid userId,
        Guid currentSessionId,
        CancellationToken ct = default
    );

    /// <summary>Signs out one of the user's own sessions; 404 if it is not theirs.</summary>
    Task LogoutSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default);

    /// <summary>Swaps a refresh token for a new access + refresh token pair. The old refresh token stops working.</summary>
    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default);

    /// <summary>
    /// Signs out one session: its access and refresh tokens stop working, while the
    /// user's other sessions stay signed in.
    /// </summary>
    Task LogoutAsync(Guid sessionId, CancellationToken ct = default);

    /// <summary>
    /// Erases the account after the user typed the confirmation word (and their password, for password accounts).
    /// 409 if they own a fridge other people use: they must delete it or remove the members first.
    /// </summary>
    Task DeleteAccountAsync(
        Guid userId,
        DeleteAccountRequest request,
        CancellationToken ct = default
    );
}
