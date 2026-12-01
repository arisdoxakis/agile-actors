namespace ApiAggregator.Application.Models;

public sealed record AggregatedItem
{
    public required string Source { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public string? Description { get; init; }
    public string? Url { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public double Relevance { get; init; }

    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
}