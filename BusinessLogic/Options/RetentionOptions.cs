using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Options;

/// <summary>Bound from "Retention" (env: Retention__PurgeAfterDays).</summary>
public class RetentionOptions
{
    public const string SectionName = "Retention";

    /// <summary>
    /// How long deleted items, fridges and members stay in the database before they are removed for good.
    /// The privacy policy promises 30 days, so only raise it together with the policy.
    /// </summary>
    [Range(1, 365)]
    public int PurgeAfterDays { get; set; } = 30;
}
