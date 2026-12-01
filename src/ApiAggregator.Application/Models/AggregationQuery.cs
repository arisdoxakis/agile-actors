namespace ApiAggregator.Application.Models;

public enum SortField { Date, Relevance, Source, Title }

public enum SortOrder { Desc, Asc }

public sealed record AggregationQuery
{
    public const int MaxPageSize = 100;

    // --- get parameters ---
    public string Keyword { get; init; } = "dotnet";
    public string City { get; init; } = "Chania,GR";

    /// <summary>Restrict to specific sources (by client Name). Empty = all.</summary>
    public IReadOnlyCollection<string> Sources { get; init; } = [];

    // --- filters ---
    public string? Category { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }

    // --- sorting / paging ---
    public SortField SortBy { get; init; } = SortField.Date;
    public SortOrder Order { get; init; } = SortOrder.Desc;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}