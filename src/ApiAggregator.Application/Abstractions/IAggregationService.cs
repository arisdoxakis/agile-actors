using ApiAggregator.Application.Models;

namespace ApiAggregator.Application.Abstractions;

public interface IAggregationService
{
    IReadOnlyCollection<string> AvailableSources { get; }

    Task<AggregationResponse> AggregateAsync(AggregationQuery query, CancellationToken cancellationToken);
}