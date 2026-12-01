using ApiAggregator.Application.Models;

namespace ApiAggregator.Application.Abstractions;

public interface ISourceCache
{
    /// <summary>Fresh copy. Null if missing or expired.</summary>
    Task<IReadOnlyList<AggregatedItem>?> GetAsync(string key, CancellationToken cancellationToken);

    /// <summary>Stores both the fresh copy and the fallback copy.</summary>
    Task SetAsync(string key, IReadOnlyList<AggregatedItem> items, CancellationToken cancellationToken);

    /// <summary>Last-known-good copy, used when the source is down. Null if none.</summary>
    Task<IReadOnlyList<AggregatedItem>?> GetFallbackAsync(string key, CancellationToken cancellationToken);
}