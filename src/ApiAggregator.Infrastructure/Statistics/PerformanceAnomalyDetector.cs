using ApiAggregator.Application.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ApiAggregator.Infrastructure.Statistics;

public sealed class PerformanceAnomalyDetector(IStatisticsStore statistics, TimeProvider timeProvider, ILogger<PerformanceAnomalyDetector> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private const double Threshold = 1.5;     // 50% slower than overall
    private const int MinRecentRequests = 3;  // don't alert on a single slow call, after 3

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                Analyze();
            }
            catch (Exception ex)
            {
                // A bug in one analysis run must not kill the background service.
                logger.LogError(ex, "Performance analysis failed");
            }
        }
    }

    public void Analyze()
    {
        foreach (var p in statistics.GetRecentPerformance(Window))
        {
            if (p.RecentRequests < MinRecentRequests || p.OverallAverageMs <= 0)
                continue;

            if (p.RecentAverageMs > p.OverallAverageMs * Threshold)
            {
                logger.LogWarning(
                    "Performance anomaly: {Source} averaged {RecentMs}ms over the last {WindowMinutes} min " +
                    "({RecentRequests} calls), {PercentSlower:0}% above its overall average of {OverallMs}ms",
                    p.Source, p.RecentAverageMs, Window.TotalMinutes, p.RecentRequests,
                    (p.RecentAverageMs / p.OverallAverageMs - 1) * 100, p.OverallAverageMs);
            }
        }
    }
}