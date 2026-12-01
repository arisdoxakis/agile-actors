using ApiAggregator.Infrastructure.Statistics;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;

namespace ApiAggregator.UnitTests.Infrastructure;

public sealed class PerformanceAnomalyDetectorTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeLogger<PerformanceAnomalyDetector> _logger = new();
    private readonly InMemoryStatisticsStore _store;
    private readonly PerformanceAnomalyDetector _detector;

    public PerformanceAnomalyDetectorTests()
    {
        _store = new InMemoryStatisticsStore(_time);
        _detector = new PerformanceAnomalyDetector(_store, _time, _logger);

        // Baseline: 10 calls at 100ms, 10 minutes ago (outside the 5-min window).
        Record("github", 100, times: 10);
        _time.Advance(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Analyze_WhenRecentAverageIsOver50PercentSlower_LogsWarning()
    {
        Record("github", 400, times: 3); // overall ≈ 169ms, recent 400ms

        _detector.Analyze();

        var warning = _logger.Collector.GetSnapshot().Should().ContainSingle().Subject;
        warning.Level.Should().Be(LogLevel.Warning);
        warning.Message.Should().Contain("github");
    }

    [Fact]
    public void Analyze_WhenRecentAverageIsWithinThreshold_LogsNothing()
    {
        Record("github", 150, times: 3); // overall ≈ 112ms, threshold ≈ 167ms

        _detector.Analyze();

        _logger.Collector.Count.Should().Be(0);
    }

    [Fact]
    public void Analyze_WithTooFewRecentCalls_LogsNothing()
    {
        Record("github", 5000, times: 2); // very slow, but only 2 calls

        _detector.Analyze();

        _logger.Collector.Count.Should().Be(0);
    }

    private void Record(string source, double ms, int times)
    {
        for (var i = 0; i < times; i++)
            _store.Record(source, TimeSpan.FromMilliseconds(ms), success: true);
    }
}