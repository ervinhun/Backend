using DataAccess.Entities;
using DataAccess.Interfaces;

namespace Tests.Fakes;

public class FakeBarcodeDatabaseRepository(params BarcodeDatabase[] rows)
    : IBarcodeDatabaseRepository
{
    public Task<IReadOnlyList<BarcodeDatabase>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BarcodeDatabase>>(rows);
}
