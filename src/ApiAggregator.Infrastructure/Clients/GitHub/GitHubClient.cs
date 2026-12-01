using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Clients.GitHub;

public sealed class GitHubClient : IExternalApiClient
{
    public const string SourceName = "github";

    // GitHub uses snake_case: map it once here instead of attributes on every DTO property.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly HttpClient _httpClient;
    private readonly GitHubOptions _options;

    public GitHubClient(HttpClient httpClient, IOptions<GitHubOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ApiAggregator/1.0"); // required by GitHub
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        _httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        if (!string.IsNullOrWhiteSpace(_options.Token))
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _options.Token);
    }

    public string Name => SourceName;

    // Repos depend only on the keyword, not the city.
    public string GetCacheKey(AggregationQuery query) =>
        $"{SourceName}:{query.Keyword.Trim().ToLowerInvariant()}";

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(AggregationQuery query, CancellationToken cancellationToken)
    {
        var url = $"search/repositories?q={Uri.EscapeDataString(query.Keyword.Trim())}" +
                  $"&sort=stars&order=desc&per_page={_options.PageSize}";

        var response = await _httpClient.GetFromJsonAsync<RepoSearchResponse>(url, JsonOptions, cancellationToken)
                       ?? throw new InvalidOperationException("GitHub returned an empty response.");

        return Map(response.Items);
    }

    private static List<AggregatedItem> Map(List<GitHubRepo> repos)
    {
        if (repos.Count == 0)
            return [];

        // Log scale: 200k vs 20k stars shouldn't be a 10x relevance gap.
        var maxScore = Math.Log10(repos.Max(r => r.StargazersCount) + 1);

        return repos.Select(r => new AggregatedItem
        {
            Source = SourceName,
            Category = ItemCategories.Repository,
            Title = r.FullName,
            Description = r.Description,
            Url = r.HtmlUrl,
            PublishedAt = r.PushedAt, // last activity is more meaningful than creation date
            Relevance = maxScore == 0 ? 0 : Math.Log10(r.StargazersCount + 1) / maxScore,
            Metadata = new Dictionary<string, string>
            {
                ["stars"] = r.StargazersCount.ToString(),
                ["forks"] = r.ForksCount.ToString(),
                ["language"] = r.Language ?? ""
            }
        }).ToList();
    }
}