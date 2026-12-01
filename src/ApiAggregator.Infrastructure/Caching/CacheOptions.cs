namespace ApiAggregator.Infrastructure.Caching;

public sealed class CacheOptions
{
    public const string SectionName = "Cache";

    /// <summary>How long a fetched result is served without calling the API again.</summary>
    public TimeSpan FreshTtl { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>How long the last-known-good copy is kept for fallback.</summary>
    public TimeSpan FallbackTtl { get; init; } = TimeSpan.FromHours(24);
}