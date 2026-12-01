namespace ApiAggregator.Infrastructure.Clients.GitHub;

internal sealed record RepoSearchResponse(int TotalCount, List<GitHubRepo> Items);

internal sealed record GitHubRepo(
    string FullName,
    string HtmlUrl,
    string? Description,
    int StargazersCount,
    int ForksCount,
    string? Language,
    DateTimeOffset? PushedAt);