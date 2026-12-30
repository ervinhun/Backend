using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Dtos.Auth;

public class DeleteAccountRequest
{
    public const string ConfirmationWord = "DELETE";

    /// <summary>Must be <see cref="ConfirmationWord"/>, typed out by the user.</summary>
    [Required, MaxLength(32)]
    public string Confirmation { get; init; } = string.Empty;

    /// <summary>Password accounts only.</summary>
    [MaxLength(128)]
    public string? CurrentPassword { get; init; }
}
