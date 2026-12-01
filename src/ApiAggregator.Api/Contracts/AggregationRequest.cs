using ApiAggregator.Application.Models;

namespace ApiAggregator.Api.Contracts;

/// <summary>Query-string parameters for GET /api/aggregation. All optional.</summary>
public sealed record AggregationRequest
{
    /// <summary>Search keyword for GitHub, Hacker News and NewsAPI. Default: "dotnet".</summary>
    public string? Keyword { get; init; }

    /// <summary>City for the weather forecast. Default: "Chania,GR".</summary>
    public string? City { get; init; }

    /// <summary>Limit to specific sources, e.g. ?sources=github&amp;sources=hackernews. Default: all.</summary>
    public string[]? Sources { get; init; }

    /// <summary>Filter by category: weather, news, tech-news, repository.</summary>
    public string? Category { get; init; }

    /// <summary>Only items published on/after this date (ISO 8601).</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Only items published on/before this date (ISO 8601).</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>Date (default), Relevance, Source or Title.</summary>
    public SortField? SortBy { get; init; }

    /// <summary>Desc (default) or Asc.</summary>
    public SortOrder? Order { get; init; }

    /// <summary>1-based page number. Default: 1.</summary>
    public int? Page { get; init; }

    /// <summary>Items per page, 1-100. Default: 20.</summary>
    public int? PageSize { get; init; }

    public AggregationQuery ToQuery()
    {
        var defaults = new AggregationQuery();

        return new AggregationQuery
        {
            Keyword = Keyword ?? defaults.Keyword,
            City = City ?? defaults.City,
            Sources = Sources ?? [],
            Category = Category,
            From = From,
            To = To,
            SortBy = SortBy ?? defaults.SortBy,
            Order = Order ?? defaults.Order,
            Page = Page ?? defaults.Page,
            PageSize = PageSize ?? defaults.PageSize
        };
    }
}