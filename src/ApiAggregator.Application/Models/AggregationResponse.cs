namespace ApiAggregator.Application.Models;

public sealed record SourceSummary(string Source, SourceStatus Status, int ItemCount, double ElapsedMs, string? Error);

public sealed record AggregationResponse(IReadOnlyList<AggregatedItem> Items, int TotalCount, int Page, int PageSize, IReadOnlyList<SourceSummary> Sources, DateTimeOffset GeneratedAt);