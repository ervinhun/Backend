namespace BusinessLogic.Dtos.Auth;

/// <param name="AuthProvider">How the account signs in: password, google or apple.</param>
public record UserDto(Guid Id, string Email, string DisplayName, string Locale, string AuthProvider);
