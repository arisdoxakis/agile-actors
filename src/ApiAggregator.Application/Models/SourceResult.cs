namespace ApiAggregator.Application.Models;

public enum SourceStatus
{
    /// <summary>Fresh data fetched from the external API.</summary>
    Ok,

    /// <summary>Served from cache, still within TTL.</summary>
    Cached,

    /// <summary>External API failed; served last-known-good data (fallback).</summary>
    Stale,

    /// <summary>External API failed and no fallback data exists.</summary>
    Unavailable
}

public sealed record SourceResult(string Source, SourceStatus Status, IReadOnlyList<AggregatedItem> Items, double ElapsedMs, string? Error = null);