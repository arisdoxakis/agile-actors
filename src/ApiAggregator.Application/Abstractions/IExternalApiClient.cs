using ApiAggregator.Application.Models;

namespace ApiAggregator.Application.Abstractions;

/// <summary>
/// Extension point: adding a new external API = implement this + register it in DI.
/// Implementations should throw on failure; the aggregator handles fallback.
/// </summary>
public interface IExternalApiClient
{
    /// <summary>Unique source name, e.g. "github". Used in filters, stats and cache keys.</summary>
    string Name { get; }

    string GetCacheKey(AggregationQuery query);

    Task<IReadOnlyList<AggregatedItem>> FetchAsync(AggregationQuery query, CancellationToken cancellationToken);
}