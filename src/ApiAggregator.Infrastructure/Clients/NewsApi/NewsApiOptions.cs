namespace ApiAggregator.Infrastructure.Clients.NewsApi;

public sealed class NewsApiOptions
{
    public const string SectionName = "ExternalApis:NewsApi";

    public string BaseUrl { get; init; } = "https://newsapi.org/v2/";
    public int PageSize { get; init; } = 20;
    public string Language { get; init; } = "en";

    public string? ApiKey { get; init; }
}