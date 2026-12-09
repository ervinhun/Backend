namespace BusinessLogic.Dtos.BarcodeDatabase;

public class BarcodeDatabaseResponse
{
    /// <summary>ISO 3166-1 alpha-2, upper case.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Size of the download in bytes.</summary>
    public long SizeBytes { get; set; }

    public int ProductCount { get; set; }

    /// <summary>When the file was last built.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
