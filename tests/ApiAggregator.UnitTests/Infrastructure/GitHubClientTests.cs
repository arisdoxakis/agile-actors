using System.Net;
using System.Text;
using ApiAggregator.Application.Models;
using ApiAggregator.Infrastructure.Clients.GitHub;
using AwesomeAssertions;
using Microsoft.Extensions.Options;

namespace ApiAggregator.UnitTests.Infrastructure;

public sealed class GitHubClientTests
{
    private const string SampleJson = """
        {
          "total_count": 2,
          "items": [
            { "full_name": "dotnet/aspire", "html_url": "https://github.com/dotnet/aspire",
              "description": "Cloud-native stack", "stargazers_count": 10000, "forks_count": 500,
              "language": "C#", "pushed_at": "2026-11-30T10:00:00Z" },
            { "full_name": "someone/tiny", "html_url": "https://github.com/someone/tiny",
              "description": null, "stargazers_count": 9, "forks_count": 0,
              "language": null, "pushed_at": null }
          ]
        }
        """;

    [Fact]
    public async Task FetchAsync_MapsGitHubJsonToAggregatedItems()
    {
        var handler = new StubHandler(HttpStatusCode.OK, SampleJson);
        var client = CreateClient(handler);

        var items = await client.FetchAsync(new AggregationQuery { Keyword = "aspire" }, CancellationToken.None);

        items.Should().HaveCount(2);

        var top = items[0];
        top.Source.Should().Be("github");
        top.Category.Should().Be(ItemCategories.Repository);
        top.Title.Should().Be("dotnet/aspire");
        top.Url.Should().Be("https://github.com/dotnet/aspire");
        top.PublishedAt.Should().Be(new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero));
        top.Relevance.Should().Be(1.0);
        top.Metadata["stars"].Should().Be("10000");

        items[1].Relevance.Should().BeApproximately(0.25, 0.01); // log10(10) / log10(10001)
        items[1].PublishedAt.Should().BeNull();
    }

    [Fact]
    public async Task FetchAsync_SendsKeywordAndRequiredHeaders()
    {
        var handler = new StubHandler(HttpStatusCode.OK, SampleJson);

        await CreateClient(handler).FetchAsync(new AggregationQuery { Keyword = "aspire" }, CancellationToken.None);

        handler.LastRequest!.RequestUri!.Query.Should().Contain("q=aspire").And.Contain("sort=stars");
        handler.LastRequest.Headers.UserAgent.Should().NotBeEmpty(); // GitHub rejects requests without one
    }

    [Fact]
    public async Task FetchAsync_OnErrorStatus_Throws_SoAggregatorCanFallBack()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.Forbidden, "{}"));

        var act = () => client.FetchAsync(new AggregationQuery(), CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    private static GitHubClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler), Options.Create(new GitHubOptions()));

    /// <summary>Returns a canned response instead of calling the network, and remembers the request.</summary>
    private sealed class StubHandler(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}