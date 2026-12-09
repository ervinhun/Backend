using DataAccess.Entities;

namespace DataAccess.Interfaces;

/// <summary>The built barcode databases (barcode_databases). The builder tool writes them; the API only reads.</summary>
public interface IBarcodeDatabaseRepository
{
    Task<IReadOnlyList<BarcodeDatabase>> GetAllAsync(CancellationToken ct = default);
}
