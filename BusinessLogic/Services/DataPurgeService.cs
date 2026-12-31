using BusinessLogic.Interfaces;
using BusinessLogic.Options;
using DataAccess.Interfaces;
using Microsoft.Extensions.Options;

namespace BusinessLogic.Services;

public class DataPurgeService(
    IDataPurgeRepository repository,
    IOptions<RetentionOptions> options,
    TimeProvider timeProvider
) : IDataPurgeService
{
    public Task<int> PurgeAsync(CancellationToken ct = default) =>
        repository.PurgeAsync(
            timeProvider.GetUtcNow().AddDays(-options.Value.PurgeAfterDays),
            ct
        );
}
