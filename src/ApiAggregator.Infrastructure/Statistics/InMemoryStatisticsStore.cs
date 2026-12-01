using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;

namespace ApiAggregator.Infrastructure.Statistics;

public sealed class InMemoryStatisticsStore(TimeProvider timeProvider) : IStatisticsStore
{
    private const double FastMs = 100;
    private const double SlowMs = 200;
    private static readonly TimeSpan KeepSamplesFor = TimeSpan.FromMinutes(15);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, SourceStats> _sources = new(StringComparer.OrdinalIgnoreCase);

    public void Record(string source, TimeSpan duration, bool success)
    {
        var ms = duration.TotalMilliseconds;
        var now = timeProvider.GetUtcNow();

        lock (_lock)
        {
            if (!_sources.TryGetValue(source, out var stats))
                _sources[source] = stats = new SourceStats();

            var bucket = ms < FastMs ? stats.Fast
                       : ms <= SlowMs ? stats.Average
                       : stats.Slow;

            bucket.Count++;
            bucket.TotalMs += ms;
            if (!success) stats.Failed++;

            // Keep only recent samples (for the anomaly detector). Pruned on write: no cleanup job needed.
            stats.Recent.Enqueue((now, ms));
            while (stats.Recent.Peek().At < now - KeepSamplesFor)
                stats.Recent.Dequeue();
        }
    }

    public IReadOnlyList<ApiStatistics> GetAll()
    {
        lock (_lock)
        {
            return _sources.Select(kv =>
            {
                var s = kv.Value;
                var total = s.Fast.Count + s.Average.Count + s.Slow.Count;
                var totalMs = s.Fast.TotalMs + s.Average.TotalMs + s.Slow.TotalMs;

                return new ApiStatistics(kv.Key, total, s.Failed, Avg(totalMs, total),
                [
                    new BucketStatistics("fast", $"< {FastMs}ms", s.Fast.Count, s.Fast.AverageMs),
                    new BucketStatistics("average", $"{FastMs}-{SlowMs}ms", s.Average.Count, s.Average.AverageMs),
                    new BucketStatistics("slow", $"> {SlowMs}ms", s.Slow.Count, s.Slow.AverageMs)
                ]);
            }).ToList();
        }
    }

    public IReadOnlyList<RecentPerformance> GetRecentPerformance(TimeSpan window)
    {
        var since = timeProvider.GetUtcNow() - window;
        var result = new List<RecentPerformance>();

        lock (_lock)
        {
            foreach (var (source, s) in _sources)
            {
                var recent = s.Recent.Where(x => x.At >= since).Select(x => x.Ms).ToList();
                if (recent.Count == 0) continue;

                var total = s.Fast.Count + s.Average.Count + s.Slow.Count;
                var totalMs = s.Fast.TotalMs + s.Average.TotalMs + s.Slow.TotalMs;

                result.Add(new RecentPerformance(source, Avg(totalMs, total), Avg(recent.Sum(), recent.Count), recent.Count));
            }
        }

        return result;
    }

    private static double Avg(double totalMs, long count) =>
        count == 0 ? 0 : Math.Round(totalMs / count, 1);

    private sealed class Bucket
    {
        public long Count;
        public double TotalMs;
        public double AverageMs => Avg(TotalMs, Count);
    }

    private sealed class SourceStats
    {
        public Bucket Fast { get; } = new();
        public Bucket Average { get; } = new();
        public Bucket Slow { get; } = new();
        public long Failed;
        public Queue<(DateTimeOffset At, double Ms)> Recent { get; } = new();
    }
}