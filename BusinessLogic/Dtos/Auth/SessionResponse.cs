namespace BusinessLogic.Dtos.Auth;

/// <summary>A signed-in device.</summary>
/// <param name="IsCurrent">True for the session the request was made with.</param>
public record SessionResponse(
    Guid Id,
    string? DeviceName,
    string Platform,
    DateTimeOffset? LastUsedAt,
    bool IsCurrent
);
