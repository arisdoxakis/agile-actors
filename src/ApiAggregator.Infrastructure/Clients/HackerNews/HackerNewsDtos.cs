using System.Text.Json.Serialization;

namespace ApiAggregator.Infrastructure.Clients.HackerNews;

internal sealed record HnSearchResponse(List<HnHit> Hits);

internal sealed record HnHit(
    string ObjectId,
    string? Title,
    string? Url,
    string? Author,
    int? Points,
    [property: JsonPropertyName("num_comments")] int? NumComments,
    [property: JsonPropertyName("created_at")] DateTimeOffset? CreatedAt);