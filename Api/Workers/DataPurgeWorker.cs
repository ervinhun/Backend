using BusinessLogic.Interfaces;

namespace Api.Workers;

/// <summary>
/// Removes data users deleted more than the retention period ago. Runs shortly after every start, then daily
/// while the instance stays up. Machines that stop when idle (fly.toml) therefore purge on each start.
/// </summary>
public class DataPurgeWorker(IServiceScopeFactory scopes, ILogger<DataPurgeWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    // Lets the migrations and seeding at startup finish first. Short, as an idle machine may stop soon after it starts.
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartupDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await PurgeAsync(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // The host is shutting down.
        }
    }

    private async Task PurgeAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var removed = await scope
                .ServiceProvider.GetRequiredService<IDataPurgeService>()
                .PurgeAsync(ct);
            logger.LogInformation("Purged {Rows} rows of deleted data", removed);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The next run tries again; a failed purge must not take the API down.
            logger.LogError(e, "Purging deleted data failed");
        }
    }
}
