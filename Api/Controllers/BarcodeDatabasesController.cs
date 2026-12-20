using Api.RateLimiting;
using BusinessLogic.Dtos.BarcodeDatabase;
using BusinessLogic.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

/// <summary>The per-country product databases the app downloads to scan barcodes offline.</summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.BarcodeDatabase)]
[Route("api/barcode-databases")]
public class BarcodeDatabasesController(IBarcodeDatabaseService databases) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<BarcodeDatabaseResponse>> GetBarcodeDatabases(
        CancellationToken ct
    ) => await databases.ListAsync(ct);

    /// <summary>The SQLite file for one country, e.g. <c>HU</c>. Supports Range requests.</summary>
    [HttpGet("{code}/download")]
    public IActionResult DownloadBarcodeDatabase(string code) =>
        PhysicalFile(
            databases.GetPath(code),
            "application/octet-stream",
            enableRangeProcessing: true
        );
}
