using ApiAggregator.Application.Abstractions;

namespace ApiAggregator.Infrastructure.Http;

public sealed class TimingHandler(IStatisticsStore statistics, TimeProvider timeProvider, string source) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var start = timeProvider.GetTimestamp();
        var success = false;

        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            success = response.IsSuccessStatusCode;
            return response;
        }
        finally
        {
            // Runs for success, HTTP errors, exceptions and timeouts alike.
            statistics.Record(source, timeProvider.GetElapsedTime(start), success);
        }
    }
}