namespace ApiAggregator.Application.Models;

public sealed record BucketStatistics(string Name, string Range, long Count, double AverageMs);

public sealed record ApiStatistics(string Source, long TotalRequests, long FailedRequests, double AverageMs, IReadOnlyList<BucketStatistics> Buckets);

public sealed record RecentPerformance(string Source, double OverallAverageMs, double RecentAverageMs, int RecentRequests);