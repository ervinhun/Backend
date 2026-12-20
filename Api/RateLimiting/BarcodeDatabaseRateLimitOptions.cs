using System.ComponentModel.DataAnnotations;

namespace Api.RateLimiting;

/// <summary>Bound from "RateLimiting:BarcodeDatabase" (env: RateLimiting__BarcodeDatabase__PermitLimit, ...).</summary>
public class BarcodeDatabaseRateLimitOptions
{
    public const string SectionName = "RateLimiting:BarcodeDatabase";

    /// <summary>List and download requests one user may make per window. A download is tens of MB.</summary>
    [Range(1, 10_000)]
    public int PermitLimit { get; set; } = 30;

    /// <summary>
    /// Requests one IP may make per window, all its users together. Accounts are cheap to make, so this is what stops
    /// one client pulling many databases through many accounts.
    /// </summary>
    [Range(1, 100_000)]
    public int IpPermitLimit { get; set; } = 120;

    [Range(1, 86_400)]
    public int WindowSeconds { get; set; } = 3600;
}
