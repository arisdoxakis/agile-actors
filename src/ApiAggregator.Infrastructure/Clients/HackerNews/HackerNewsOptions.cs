namespace ApiAggregator.Infrastructure.Clients.HackerNews;

public sealed class HackerNewsOptions
{
    public const string SectionName = "ExternalApis:HackerNews";

    public string BaseUrl { get; init; } = "https://hn.algolia.com/api/v1/";
    public string ItemUrl { get; init; } = "https://news.ycombinator.com/item?id=";
    public int PageSize { get; init; } = 20;
}