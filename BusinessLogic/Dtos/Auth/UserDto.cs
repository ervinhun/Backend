namespace BusinessLogic.Dtos.Auth;

/// <param name="NotificationsEnabled">The user's notifications switch, the same on every device.</param>
/// <param name="AuthProvider">How the account signs in: password, google or apple.</param>
public record UserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Locale,
    string AuthProvider,
    bool NotificationsEnabled
);
