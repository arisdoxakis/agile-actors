using System.Text.Json;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Caching;

public sealed class RedisSourceCache(
    IDistributedCache cache,
    IOptions<CacheOptions> options,
    ILogger<RedisSourceCache> logger) : ISourceCache
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly CacheOptions _options = options.Value;

    public Task<IReadOnlyList<AggregatedItem>?> GetAsync(string key, CancellationToken cancellationToken) => ReadAsync(FreshKey(key), cancellationToken);

    public Task<IReadOnlyList<AggregatedItem>?> GetFallbackAsync(string key, CancellationToken cancellationToken) => ReadAsync(FallbackKey(key), cancellationToken);

    public async Task SetAsync(string key, IReadOnlyList<AggregatedItem> items, CancellationToken cancellationToken)
    {
        try
        {
            // Serialize once, write both copies in parallel with different TTLs.
            var bytes = JsonSerializer.SerializeToUtf8Bytes(items, JsonOptions);

            await Task.WhenAll(
                cache.SetAsync(FreshKey(key), bytes, Expires(_options.FreshTtl), cancellationToken),
                cache.SetAsync(FallbackKey(key), bytes, Expires(_options.FallbackTtl), cancellationToken));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cache write failed for {Key}", key);
        }
    }

    private async Task<IReadOnlyList<AggregatedItem>?> ReadAsync(string fullKey, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await cache.GetAsync(fullKey, cancellationToken);
            return bytes is null
                ? null
                : JsonSerializer.Deserialize<List<AggregatedItem>>(bytes, JsonOptions);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cache read failed for {Key}", fullKey);
            return null; // treat as a miss
        }
    }

    private static DistributedCacheEntryOptions Expires(TimeSpan ttl) => new() { AbsoluteExpirationRelativeToNow = ttl };

    private static string FreshKey(string key) => $"agg:fresh:{key}";
    private static string FallbackKey(string key) => $"agg:fallback:{key}";
}