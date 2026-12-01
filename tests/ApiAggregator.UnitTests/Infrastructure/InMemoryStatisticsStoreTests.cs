using ApiAggregator.Infrastructure.Statistics;
using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;

namespace ApiAggregator.UnitTests.Infrastructure;

public sealed class InMemoryStatisticsStoreTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryStatisticsStore _store;

    public InMemoryStatisticsStoreTests() => _store = new InMemoryStatisticsStore(_time);

    // ---------- buckets & averages ----------

    [Theory]
    [InlineData(50, "fast")]
    [InlineData(99.9, "fast")]
    [InlineData(100, "average")]
    [InlineData(200, "average")]
    [InlineData(200.1, "slow")]
    [InlineData(1500, "slow")]
    public void Record_PutsCallInCorrectBucket(double ms, string expectedBucket)
    {
        _store.Record("github", TimeSpan.FromMilliseconds(ms), success: true);

        var stats = _store.GetAll().Single();
        stats.Buckets.Single(b => b.Count == 1).Name.Should().Be(expectedBucket);
    }

    [Fact]
    public void GetAll_ComputesTotalsAndAveragesPerBucket()
    {
        _store.Record("github", TimeSpan.FromMilliseconds(50), success: true);
        _store.Record("github", TimeSpan.FromMilliseconds(70), success: true);
        _store.Record("github", TimeSpan.FromMilliseconds(300), success: false);

        var stats = _store.GetAll().Single();

        stats.TotalRequests.Should().Be(3);
        stats.FailedRequests.Should().Be(1);
        stats.AverageMs.Should().Be(140); // (50 + 70 + 300) / 3
        stats.Buckets.Single(b => b.Name == "fast").AverageMs.Should().Be(60);
        stats.Buckets.Single(b => b.Name == "slow").Count.Should().Be(1);
        stats.Buckets.Single(b => b.Name == "average").Count.Should().Be(0);
    }

    [Fact]
    public void Record_KeepsSourcesSeparate_AndIgnoresNameCasing()
    {
        _store.Record("github", TimeSpan.FromMilliseconds(100), success: true);
        _store.Record("GitHub", TimeSpan.FromMilliseconds(100), success: true);
        _store.Record("newsapi", TimeSpan.FromMilliseconds(100), success: true);

        var all = _store.GetAll();

        all.Should().HaveCount(2);
        all.Single(s => s.Source.Equals("github", StringComparison.OrdinalIgnoreCase))
           .TotalRequests.Should().Be(2);
    }

    // ---------- thread-safety ----------

    [Fact]
    public async Task Record_UnderConcurrentWritesAndReads_LosesNothing()
    {
        const int callsPerSource = 25_000;
        string[] sources = ["openmeteo", "github", "hackernews", "newsapi"];

        // Readers hammer GetAll while writers record: must never throw or see torn state.
        using var cts = new CancellationTokenSource();
        var reader = Task.Run(() =>
        {
            while (!cts.IsCancellationRequested)
            {
                foreach (var s in _store.GetAll())
                    s.Buckets.Sum(b => b.Count).Should().Be(s.TotalRequests);
            }
        });

        Parallel.For(0, callsPerSource * sources.Length, i =>
            _store.Record(
                sources[i % sources.Length],
                TimeSpan.FromMilliseconds(150),
                success: (i / sources.Length) % 10 != 0)); // every 10th call OF EACH SOURCE fails

        await cts.CancelAsync();
        await reader;

        var all = _store.GetAll();
        all.Should().HaveCount(sources.Length);
        all.Select(s => s.TotalRequests).Should().AllBeEquivalentTo(callsPerSource);
        all.Select(s => s.FailedRequests).Should().AllBeEquivalentTo(callsPerSource / 10);
        all.Select(s => s.AverageMs).Should().AllBeEquivalentTo(150);
    }

    // ---------- recent window (for anomaly detection) ----------

    [Fact]
    public void GetRecentPerformance_ComparesWindowAgainstOverall()
    {
        _store.Record("github", TimeSpan.FromMilliseconds(100), success: true);
        _time.Advance(TimeSpan.FromMinutes(10));
        _store.Record("github", TimeSpan.FromMilliseconds(300), success: true);

        var recent = _store.GetRecentPerformance(TimeSpan.FromMinutes(5)).Single();

        recent.RecentRequests.Should().Be(1);
        recent.RecentAverageMs.Should().Be(300);
        recent.OverallAverageMs.Should().Be(200);
    }

    [Fact]
    public void GetRecentPerformance_OmitsSourcesWithNoRecentCalls()
    {
        _store.Record("github", TimeSpan.FromMilliseconds(100), success: true);
        _time.Advance(TimeSpan.FromMinutes(10));

        _store.GetRecentPerformance(TimeSpan.FromMinutes(5)).Should().BeEmpty();
    }

    [Fact]
    public void Record_PrunesSamplesOlderThanRetention_ButKeepsTotals()
    {
        _store.Record("github", TimeSpan.FromMilliseconds(100), success: true);
        _time.Advance(TimeSpan.FromMinutes(20)); // retention is 15 min
        _store.Record("github", TimeSpan.FromMilliseconds(100), success: true);

        // Even with a huge window, the pruned sample is gone...
        _store.GetRecentPerformance(TimeSpan.FromHours(1)).Single().RecentRequests.Should().Be(1);
        // ...but all-time totals still count it.
        _store.GetAll().Single().TotalRequests.Should().Be(2);
    }
}