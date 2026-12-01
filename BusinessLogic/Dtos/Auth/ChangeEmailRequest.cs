using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Dtos.Auth;

public class ChangeEmailRequest
{
    [Required, EmailAddress, MaxLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required, MaxLength(128)]
    public string CurrentPassword { get; init; } = string.Empty;
}
