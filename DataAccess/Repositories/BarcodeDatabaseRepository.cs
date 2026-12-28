using DataAccess.Entities;
using DataAccess.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DataAccess.Repositories;

public class BarcodeDatabaseRepository(AppDbContext db) : IBarcodeDatabaseRepository
{
    public async Task<IReadOnlyList<BarcodeDatabase>> GetAllAsync(CancellationToken ct = default) =>
        await db.BarcodeDatabases.AsNoTracking().OrderBy(d => d.Code).ToListAsync(ct);
}
