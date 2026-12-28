using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Dtos.Auth;

public class ChangeDisplayNameRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public string DisplayName { get; init; } = string.Empty;
}
