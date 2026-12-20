namespace DataAccess.Entities;

/// <summary>Maps the <c>users</c> table (db/migrations/V2__users.sql).</summary>
public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;

    /// <summary>Null for accounts that sign in through an external provider.</summary>
    public string? PasswordHash { get; set; }

    public string AuthProvider { get; set; } = AuthProviders.Password;
    public string DefaultDisplayName { get; set; } = string.Empty;
    public string Locale { get; set; } = "en";

    // Default to true in C#; a HasDefaultValue(true) would make EF skip sending false.
    /// <summary>The user's own notifications switch, shared by all their devices.</summary>
    public bool NotificationsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Linked external sign-ins. Added together with the user when it is created.</summary>
    public List<UserLogin> Logins { get; set; } = [];
}

public static class AuthProviders
{
    public const string Password = "password";
    public const string Google = "google";
    public const string Apple = "apple";
}
