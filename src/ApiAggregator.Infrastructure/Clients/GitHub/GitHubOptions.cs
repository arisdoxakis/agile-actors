namespace ApiAggregator.Infrastructure.Clients.GitHub;

public sealed class GitHubOptions
{
    public const string SectionName = "ExternalApis:GitHub";

    public string BaseUrl { get; init; } = "https://api.github.com/";
    public int PageSize { get; init; } = 20;

    public string? Token { get; init; }
}