using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Exceptions;
using ApiAggregator.Application.Models;
using ApiAggregator.Application.Services;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace ApiAggregator.UnitTests.Application;

public sealed class AggregationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeSourceCache _cache = new();
    private readonly FakeTimeProvider _time = new(Now);

    // ---------- parallel fetch & merge ----------

    [Fact]
    public async Task Aggregate_MergesItemsFromAllSources()
    {
        var service = CreateService(
            Client("a", Item("a", "A1"), Item("a", "A2")),
            Client("b", Item("b", "B1")));

        var response = await service.AggregateAsync(new AggregationQuery(), CancellationToken.None);

        response.Items.Select(i => i.Title).Should().BeEquivalentTo(["A1", "A2", "B1"]);
        response.Sources.Should().OnlyContain(s => s.Status == SourceStatus.Ok);
    }

    [Fact]
    public async Task Aggregate_CallsSourcesConcurrently()
    {
        // Each source waits until the OTHER has started. Sequential calls would time out.
        var aStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var a = ClientThat("a", async ct =>
        {
            aStarted.SetResult();
            await bStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
            return [Item("a", "A")];
        });
        var b = ClientThat("b", async ct =>
        {
            bStarted.SetResult();
            await aStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), ct);
            return [Item("b", "B")];
        });

        var response = await CreateService(a, b).AggregateAsync(new AggregationQuery(), CancellationToken.None);

        response.Sources.Should().OnlyContain(s => s.Status == SourceStatus.Ok);
    }

    [Fact]
    public async Task Aggregate_WithSourcesFilter_CallsOnlySelectedSources()
    {
        var a = Client("a", Item("a", "A"));
        var b = Client("b", Item("b", "B"));

        await CreateService(a, b).AggregateAsync(new AggregationQuery { Sources = ["A"] }, CancellationToken.None);

        await a.ReceivedWithAnyArgs(1).FetchAsync(default!, default);
        await b.DidNotReceiveWithAnyArgs().FetchAsync(default!, default);
    }

    // ---------- caching & fallback ----------

    [Fact]
    public async Task Aggregate_WhenCached_DoesNotCallSource()
    {
        var client = Client("a", Item("a", "fresh"));
        _cache.Fresh["a:key"] = [Item("a", "from-cache")];

        var response = await CreateService(client).AggregateAsync(new AggregationQuery(), CancellationToken.None);

        response.Items.Single().Title.Should().Be("from-cache");
        response.Sources.Single().Status.Should().Be(SourceStatus.Cached);
        await client.DidNotReceiveWithAnyArgs().FetchAsync(default!, default);
    }

    [Fact]
    public async Task Aggregate_AfterLiveFetch_StoresResultInCache()
    {
        await CreateService(Client("a", Item("a", "A"))).AggregateAsync(new AggregationQuery(), CancellationToken.None);

        _cache.Fresh.Should().ContainKey("a:key");
        _cache.Fallback.Should().ContainKey("a:key");
    }

    [Fact]
    public async Task Aggregate_WhenSourceFails_OtherSourcesStillReturn()
    {
        var service = CreateService(Client("ok", Item("ok", "OK")), FailingClient("broken"));

        var response = await service.AggregateAsync(new AggregationQuery(), CancellationToken.None);

        response.Items.Should().ContainSingle(i => i.Title == "OK");
        var broken = response.Sources.Single(s => s.Source == "broken");
        broken.Status.Should().Be(SourceStatus.Unavailable);
        broken.Error.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Aggregate_WhenSourceFails_ServesLastKnownGood()
    {
        _cache.Fallback["broken:key"] = [Item("broken", "old but useful")];

        var response = await CreateService(FailingClient("broken"))
            .AggregateAsync(new AggregationQuery(), CancellationToken.None);

        response.Items.Single().Title.Should().Be("old but useful");
        response.Sources.Single().Status.Should().Be(SourceStatus.Stale);
    }

    [Fact]
    public async Task Aggregate_WhenCallerCancels_PropagatesCancellation()
    {
        var client = ClientThat("a", ct => Task.FromCanceled<IReadOnlyList<AggregatedItem>>(ct));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => CreateService(client).AggregateAsync(new AggregationQuery(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // ---------- filtering ----------

    [Fact]
    public async Task Aggregate_FiltersByCategory_CaseInsensitive()
    {
        var service = CreateService(Client("a",
            Item("a", "News", category: "news"),
            Item("a", "Repo", category: "repository")));

        var response = await service.AggregateAsync(new AggregationQuery { Category = "NEWS" }, CancellationToken.None);

        response.Items.Should().ContainSingle().Which.Title.Should().Be("News");
    }

    [Fact]
    public async Task Aggregate_FiltersByDateRange_AndExcludesUndatedItems()
    {
        var service = CreateService(Client("a",
            Item("a", "Too old", Now.AddDays(-10)),
            Item("a", "In range", Now.AddDays(-2)),
            Item("a", "No date", date: null)));

        var response = await service.AggregateAsync(
            new AggregationQuery { From = Now.AddDays(-5), To = Now }, CancellationToken.None);

        response.Items.Should().ContainSingle().Which.Title.Should().Be("In range");
    }

    // ---------- sorting & paging ----------

    [Fact]
    public async Task Aggregate_SortsByDateDesc_WithUndatedLast()
    {
        var service = CreateService(Client("a",
            Item("a", "Old", Now.AddDays(-3)),
            Item("a", "Undated", date: null),
            Item("a", "New", Now)));

        var response = await service.AggregateAsync(
            new AggregationQuery { SortBy = SortField.Date, Order = SortOrder.Desc }, CancellationToken.None);

        response.Items.Select(i => i.Title).Should().Equal("New", "Old", "Undated");
    }

    [Fact]
    public async Task Aggregate_SortsByRelevanceAsc()
    {
        var service = CreateService(Client("a",
            Item("a", "High", relevance: 0.9),
            Item("a", "Low", relevance: 0.1)));

        var response = await service.AggregateAsync(
            new AggregationQuery { SortBy = SortField.Relevance, Order = SortOrder.Asc }, CancellationToken.None);

        response.Items.Select(i => i.Title).Should().Equal("Low", "High");
    }

    [Fact]
    public async Task Aggregate_PagesAfterFilteringAndSorting()
    {
        var service = CreateService(Client("a",
            Item("a", "1"), Item("a", "2"), Item("a", "3"), Item("a", "4"), Item("a", "5")));

        var response = await service.AggregateAsync(new AggregationQuery
        {
            SortBy = SortField.Title, Order = SortOrder.Asc, Page = 2, PageSize = 2
        }, CancellationToken.None);

        response.Items.Select(i => i.Title).Should().Equal("3", "4");
        response.TotalCount.Should().Be(5);
    }

    // ---------- validation ----------

    [Fact]
    public async Task Aggregate_WithUnknownSource_ThrowsInvalidQuery()
    {
        var act = () => CreateService(Client("a")).AggregateAsync(
            new AggregationQuery { Sources = ["banana"] }, CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidQueryException>())
            .Which.Errors.Should().ContainKey(nameof(AggregationQuery.Sources));
    }

    [Fact]
    public async Task Aggregate_WithFromAfterTo_ThrowsInvalidQuery()
    {
        var act = () => CreateService(Client("a")).AggregateAsync(
            new AggregationQuery { From = Now, To = Now.AddDays(-1) }, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidQueryException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(AggregationQuery.MaxPageSize + 1)]
    public async Task Aggregate_WithInvalidPageSize_ThrowsInvalidQuery(int pageSize)
    {
        var act = () => CreateService(Client("a")).AggregateAsync(
            new AggregationQuery { PageSize = pageSize }, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidQueryException>();
    }

    // ---------- helpers ----------

    private AggregationService CreateService(params IExternalApiClient[] clients) =>
        new(clients, _cache, _time, NullLogger<AggregationService>.Instance);

    private static AggregatedItem Item(
        string source, string title, DateTimeOffset? date = default, double relevance = 0.5, string category = "news") =>
        new()
        {
            Source = source,
            Title = title,
            Category = category,
            PublishedAt = date,
            Relevance = relevance
        };

    private static IExternalApiClient Client(string name, params AggregatedItem[] items)
    {
        IReadOnlyList<AggregatedItem> list = items;
        return ClientThat(name, _ => Task.FromResult(list));
    }

    private static IExternalApiClient FailingClient(string name) =>
        ClientThat(name, _ => Task.FromException<IReadOnlyList<AggregatedItem>>(new HttpRequestException("boom")));

    private static IExternalApiClient ClientThat(
        string name, Func<CancellationToken, Task<IReadOnlyList<AggregatedItem>>> fetch)
    {
        var client = Substitute.For<IExternalApiClient>();
        client.Name.Returns(name);
        client.GetCacheKey(Arg.Any<AggregationQuery>()).Returns($"{name}:key");
        client.FetchAsync(Arg.Any<AggregationQuery>(), Arg.Any<CancellationToken>())
              .Returns(ci => fetch(ci.Arg<CancellationToken>()));
        return client;
    }

    /// <summary>Simple dictionary-backed cache: easier to read and assert on than a mock.</summary>
    private sealed class FakeSourceCache : ISourceCache
    {
        public Dictionary<string, IReadOnlyList<AggregatedItem>> Fresh { get; } = [];
        public Dictionary<string, IReadOnlyList<AggregatedItem>> Fallback { get; } = [];

        public Task<IReadOnlyList<AggregatedItem>?> GetAsync(string key, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AggregatedItem>?>(Fresh.GetValueOrDefault(key));

        public Task SetAsync(string key, IReadOnlyList<AggregatedItem> items, CancellationToken ct)
        {
            Fresh[key] = items;
            Fallback[key] = items;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AggregatedItem>?> GetFallbackAsync(string key, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AggregatedItem>?>(Fallback.GetValueOrDefault(key));
    }
}