namespace DataAccess.Entities;

/// <summary>Maps the <c>barcode_databases</c> table (db/migrations/V20__barcode_databases.sql): one built country file.</summary>
public class BarcodeDatabase
{
    /// <summary>ISO 3166-1 alpha-2, upper case.</summary>
    public string Code { get; set; } = string.Empty;

    public int ProductCount { get; set; }
    public long SizeBytes { get; set; }

    /// <summary>When the file was last built.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
