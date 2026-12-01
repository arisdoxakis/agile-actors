namespace ApiAggregator.Infrastructure.Clients.NewsApi;

internal sealed record NewsApiResponse(string Status, int TotalResults, List<NewsArticle> Articles);

internal sealed record NewsArticle(
    NewsSource? Source,
    string? Author,
    string? Title,
    string? Description,
    string? Url,
    DateTimeOffset? PublishedAt);

internal sealed record NewsSource(string? Id, string? Name);