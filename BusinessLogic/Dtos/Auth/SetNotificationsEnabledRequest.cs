using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Dtos.Auth;

public class SetNotificationsEnabledRequest
{
    // Nullable so that a body without it is rejected instead of silently meaning false.
    [Required]
    public bool? Enabled { get; init; }
}
