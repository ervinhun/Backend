using System.ComponentModel.DataAnnotations;

namespace BusinessLogic.Options;

/// <summary>Bound from "BarcodeDatabases" (env: BarcodeDatabases__Directory).</summary>
public class BarcodeDatabaseOptions
{
    public const string SectionName = "BarcodeDatabases";

    /// <summary>
    /// Where the per-country SQLite files (<c>HU.db</c>, ...) are. Built offline by Tools/BarcodeDbBuilder and
    /// only read here, so it can be a read-only mount. A missing folder means no databases are offered.
    /// </summary>
    [Required]
    public string Directory { get; set; } = "barcode-dbs";
}
