namespace BusinessLogic.Interfaces;

public interface IDataPurgeService
{
    /// <summary>Removes what has been deleted for longer than the retention period. Returns the rows removed.</summary>
    Task<int> PurgeAsync(CancellationToken ct = default);
}
