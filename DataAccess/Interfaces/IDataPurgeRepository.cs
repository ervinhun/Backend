namespace DataAccess.Interfaces;

/// <summary>Permanently removes what users deleted, once it has been soft-deleted for long enough.</summary>
public interface IDataPurgeRepository
{
    /// <summary>
    /// Hard-deletes items, containers, fridges and fridge members soft-deleted before <paramref name="cutoff"/>,
    /// with the rows that hang off them. Everything goes in one transaction, so it all goes or none of it does.
    /// Returns how many rows were removed; 0 also when another instance is already purging.
    /// </summary>
    Task<int> PurgeAsync(DateTimeOffset cutoff, CancellationToken ct = default);
}
