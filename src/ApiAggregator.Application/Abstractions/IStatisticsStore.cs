using ApiAggregator.Application.Models;

namespace ApiAggregator.Application.Abstractions;

public interface IStatisticsStore
{
    void Record(string source, TimeSpan duration, bool success);

    IReadOnlyList<ApiStatistics> GetAll();

    IReadOnlyList<RecentPerformance> GetRecentPerformance(TimeSpan window);
}