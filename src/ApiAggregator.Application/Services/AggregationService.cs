using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Exceptions;
using ApiAggregator.Application.Models;
using Microsoft.Extensions.Logging;

namespace ApiAggregator.Application.Services;

public sealed class AggregationService : IAggregationService
{
    private readonly IReadOnlyDictionary<string, IExternalApiClient> _clients;
    private readonly ISourceCache _cache;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AggregationService> _logger;

    public AggregationService(IEnumerable<IExternalApiClient> clients, ISourceCache cache, TimeProvider timeProvider, ILogger<AggregationService> logger)
    {
        _clients = clients.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        _cache = cache;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public IReadOnlyCollection<string> AvailableSources => _clients.Keys.ToArray();

    public async Task<AggregationResponse> AggregateAsync(AggregationQuery query, CancellationToken cancellationToken)
    {
        Validate(query);

        var selected = query.Sources.Count == 0
            ? _clients.Values
            : query.Sources.Select(s => _clients[s]);

        // All sources in parallel. FetchSourceAsync never throws (except on caller cancellation),
        // so one failing API cannot fail the whole request.
        var results = await Task.WhenAll(selected.Select(c => FetchSourceAsync(c, query, cancellationToken)));

        var filtered = Sort(Filter(results.SelectMany(r => r.Items), query), query).ToList();

        var page = filtered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        var summaries = results
            .Select(r => new SourceSummary(r.Source, r.Status, r.Items.Count, r.ElapsedMs, r.Error))
            .ToList();

        return new AggregationResponse(
            page,
            filtered.Count,
            query.Page,
            query.PageSize,
            summaries,
            _timeProvider.GetUtcNow());
    }

    private async Task<SourceResult> FetchSourceAsync(IExternalApiClient client, AggregationQuery query, CancellationToken cancellationToken)
    {
        var key = client.GetCacheKey(query);
        var start = _timeProvider.GetTimestamp();

        // 1. Fresh cache hit -> no external call at all
        var cached = await _cache.GetAsync(key, cancellationToken);
        if (cached is not null)
            return new SourceResult(client.Name, SourceStatus.Cached, cached, ElapsedMs(start));

        try
        {
            // 2. Live call (retries/timeouts happen inside the HttpClient resilience pipeline)
            var fresh = await client.FetchAsync(query, cancellationToken);
            await _cache.SetAsync(key, fresh, cancellationToken);

            return new SourceResult(client.Name, SourceStatus.Ok, fresh, ElapsedMs(start));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // the caller gave up - don't mask it as a source failure
        }
        catch (Exception ex)
        {
            // 3. Source failed after retries -> fallback to last-known-good
            _logger.LogWarning(ex, "Source {Source} failed; trying fallback", client.Name);

            var fallback = await _cache.GetFallbackAsync(key, cancellationToken);
            var message = $"{client.Name} is currently unavailable.";

            return fallback is null
                ? new SourceResult(client.Name, SourceStatus.Unavailable, [], ElapsedMs(start), message)
                : new SourceResult(client.Name, SourceStatus.Stale, fallback, ElapsedMs(start), message);
        }
    }

    private static IEnumerable<AggregatedItem> Filter(IEnumerable<AggregatedItem> items, AggregationQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Category))
            items = items.Where(i => string.Equals(i.Category, query.Category, StringComparison.OrdinalIgnoreCase));

        // Items without a date can't satisfy a date range, so they're excluded when one is given.
        if (query.From is { } from)
            items = items.Where(i => i.PublishedAt >= from);

        if (query.To is { } to)
            items = items.Where(i => i.PublishedAt <= to);

        return items;
    }

    private static IEnumerable<AggregatedItem> Sort(IEnumerable<AggregatedItem> items, AggregationQuery query)
    {
        var desc = query.Order == SortOrder.Desc;

        return query.SortBy switch
        {
            // Undated items always go last, regardless of direction.
            SortField.Date => desc
                ? items.OrderBy(i => i.PublishedAt is null).ThenByDescending(i => i.PublishedAt)
                : items.OrderBy(i => i.PublishedAt is null).ThenBy(i => i.PublishedAt),
            SortField.Relevance => desc
                ? items.OrderByDescending(i => i.Relevance)
                : items.OrderBy(i => i.Relevance),
            SortField.Source => desc
                ? items.OrderByDescending(i => i.Source, StringComparer.OrdinalIgnoreCase)
                : items.OrderBy(i => i.Source, StringComparer.OrdinalIgnoreCase),
            SortField.Title => desc
                ? items.OrderByDescending(i => i.Title, StringComparer.OrdinalIgnoreCase)
                : items.OrderBy(i => i.Title, StringComparer.OrdinalIgnoreCase),
            _ => items
        };
    }

    private void Validate(AggregationQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (query.Page < 1)
            errors[nameof(query.Page)] = ["Page must be >= 1."];

        if (query.PageSize is < 1 or > AggregationQuery.MaxPageSize)
            errors[nameof(query.PageSize)] = [$"PageSize must be between 1 and {AggregationQuery.MaxPageSize}."];

        if (query.From > query.To)
            errors[nameof(query.From)] = ["From must be earlier than To."];

        if (string.IsNullOrWhiteSpace(query.Keyword))
            errors[nameof(query.Keyword)] = ["Keyword is required."];

        if (string.IsNullOrWhiteSpace(query.City))
            errors[nameof(query.City)] = ["City is required."];

        var unknown = query.Sources.Where(s => !_clients.ContainsKey(s)).ToArray();
        if (unknown.Length > 0)
            errors[nameof(query.Sources)] =
                [$"Unknown source(s): {string.Join(", ", unknown)}. Available: {string.Join(", ", _clients.Keys)}."];

        if (errors.Count > 0)
            throw new InvalidQueryException(errors);
    }

    private double ElapsedMs(long start) => Math.Round(_timeProvider.GetElapsedTime(start).TotalMilliseconds, 1);
}