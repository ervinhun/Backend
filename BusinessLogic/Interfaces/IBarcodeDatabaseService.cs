using BusinessLogic.Dtos.BarcodeDatabase;

namespace BusinessLogic.Interfaces;

public interface IBarcodeDatabaseService
{
    /// <summary>The countries that have a database ready, by name.</summary>
    Task<IReadOnlyList<BarcodeDatabaseResponse>> ListAsync(CancellationToken ct = default);

    /// <summary>The file to send for a country. Throws if the code is not a known country or it has no database.</summary>
    string GetPath(string code);
}
