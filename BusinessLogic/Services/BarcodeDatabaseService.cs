using BusinessLogic.Constants;
using BusinessLogic.Dtos.BarcodeDatabase;
using BusinessLogic.Exceptions;
using BusinessLogic.Interfaces;
using BusinessLogic.Options;
using DataAccess.Interfaces;
using Microsoft.Extensions.Options;

namespace BusinessLogic.Services;

public class BarcodeDatabaseService(
    IBarcodeDatabaseRepository databases,
    IOptions<BarcodeDatabaseOptions> options
) : IBarcodeDatabaseService
{
    // Paths are built only from codes in BarcodeCountries, never from the request.
    // Absolute, as PhysicalFile refuses a relative path.
    private string PathFor(string code) => Path.Combine(Path.GetFullPath(options.Value.Directory), code + ".db");

    // A row without its file (deleted by hand, or a volume that wasn't mounted) is not offered.
    public async Task<IReadOnlyList<BarcodeDatabaseResponse>> ListAsync(CancellationToken ct = default) =>
        (await databases.GetAllAsync(ct))
            .Where(d => BarcodeCountries.Names.ContainsKey(d.Code) && File.Exists(PathFor(d.Code)))
            .Select(d => new BarcodeDatabaseResponse
            {
                Code = d.Code,
                Name = BarcodeCountries.Names[d.Code],
                SizeBytes = new FileInfo(PathFor(d.Code)).Length,
                ProductCount = d.ProductCount,
                UpdatedAt = d.UpdatedAt,
            })
            .OrderBy(d => d.Name)
            .ToList();

    public string GetPath(string code) =>
        BarcodeCountries.Names.ContainsKey(code) && File.Exists(PathFor(code))
            ? PathFor(code)
            : throw new NotFoundException("No barcode database for this country.");
}
