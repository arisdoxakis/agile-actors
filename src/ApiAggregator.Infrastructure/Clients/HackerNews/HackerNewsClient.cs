using System.Net.Http.Json;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Clients.HackerNews;

public sealed class HackerNewsClient : IExternalApiClient
{
    public const string SourceName = "hackernews";

    private readonly HttpClient _httpClient;
    private readonly HackerNewsOptions _options;

    public HackerNewsClient(HttpClient httpClient, IOptions<HackerNewsOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public string Name => SourceName;

    public string GetCacheKey(AggregationQuery query) =>
        $"{SourceName}:{query.Keyword.Trim().ToLowerInvariant()}";

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(AggregationQuery query, CancellationToken cancellationToken)
    {
        // tags=story excludes comments/polls; results come back ranked by Algolia's relevance.
        var url = $"search?query={Uri.EscapeDataString(query.Keyword.Trim())}" +
                  $"&tags=story&hitsPerPage={_options.PageSize}";

        var response = await _httpClient.GetFromJsonAsync<HnSearchResponse>(url, cancellationToken)
                       ?? throw new InvalidOperationException("Hacker News returned an empty response.");

        return Map(response.Hits);
    }

    private List<AggregatedItem> Map(List<HnHit> hits)
    {
        var count = hits.Count;

        return hits
            .Where(h => !string.IsNullOrWhiteSpace(h.Title))
            .Select((h, i) => new AggregatedItem
            {
                Source = SourceName,
                Category = ItemCategories.TechNews,
                Title = h.Title!,
                Description = $"{h.Points ?? 0} points · {h.NumComments ?? 0} comments · by {h.Author}",
                // "Ask HN" posts have no external URL - link to the discussion instead.
                Url = string.IsNullOrWhiteSpace(h.Url) ? _options.ItemUrl + h.ObjectId : h.Url,
                PublishedAt = h.CreatedAt,
                Relevance = 1.0 - (double)i / count, // keep Algolia's own ranking
                Metadata = new Dictionary<string, string>
                {
                    ["points"] = (h.Points ?? 0).ToString(),
                    ["comments"] = (h.NumComments ?? 0).ToString(),
                    ["author"] = h.Author ?? "",
                    ["discussionUrl"] = _options.ItemUrl + h.ObjectId
                }
            }).ToList();
    }
}