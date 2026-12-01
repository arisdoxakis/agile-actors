using System.Net.Http.Json;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Clients.NewsApi;

public sealed class NewsApiClient : IExternalApiClient
{
    public const string SourceName = "newsapi";
    private const string RemovedMarker = "[Removed]";

    private readonly HttpClient _httpClient;
    private readonly NewsApiOptions _options;

    public NewsApiClient(HttpClient httpClient, IOptions<NewsApiOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ApiAggregator/1.0");

        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
            _httpClient.DefaultRequestHeaders.Add("X-Api-Key", _options.ApiKey); // header, never in the URL
    }

    public string Name => SourceName;

    public string GetCacheKey(AggregationQuery query) => $"{SourceName}:{query.Keyword.Trim().ToLowerInvariant()}";

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(AggregationQuery query, CancellationToken cancellationToken)
    {
        // Missing key = misconfiguration: fail this source only, the other three keep working.
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException("NewsApi:ApiKey is not configured.");

        var url = $"everything?q={Uri.EscapeDataString(query.Keyword.Trim())}" +
                  $"&sortBy=relevancy&language={_options.Language}&pageSize={_options.PageSize}";

        var response = await _httpClient.GetFromJsonAsync<NewsApiResponse>(url, cancellationToken)
                       ?? throw new InvalidOperationException("NewsAPI returned an empty response.");

        return Map(response.Articles);
    }

    private static List<AggregatedItem> Map(List<NewsArticle> articles)
    {
        // NewsAPI returns "[Removed]" placeholders for deleted articles - drop them.
        var valid = articles
            .Where(a => !string.IsNullOrWhiteSpace(a.Title) && a.Title != RemovedMarker)
            .ToList();

        return valid.Select((a, i) => new AggregatedItem
        {
            Source = SourceName,
            Category = ItemCategories.News,
            Title = a.Title!,
            Description = a.Description,
            Url = a.Url,
            PublishedAt = a.PublishedAt,
            Relevance = 1.0 - (double)i / valid.Count, // sortBy=relevancy -> keep NewsAPI's ranking
            Metadata = new Dictionary<string, string>
            {
                ["publisher"] = a.Source?.Name ?? "",
                ["author"] = a.Author ?? ""
            }
        }).ToList();
    }
}