using ApiAggregator.Application.Abstractions;
using ApiAggregator.Infrastructure.Caching;
using ApiAggregator.Infrastructure.Clients.GitHub;
using ApiAggregator.Infrastructure.Clients.HackerNews;
using ApiAggregator.Infrastructure.Clients.NewsApi;
using ApiAggregator.Infrastructure.Clients.OpenMeteo;
using ApiAggregator.Infrastructure.Http;
using ApiAggregator.Infrastructure.Statistics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ApiAggregator.Infrastructure.Auth;
using ApiAggregator.Infrastructure.Persistence;
using ApiAggregator.Infrastructure.Entities;
using Microsoft.AspNetCore.Identity;

namespace ApiAggregator.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Caching - IDistributedCache itself is registered in the Api by Aspire (AddRedisDistributedCache).
        services.Configure<CacheOptions>(configuration.GetSection(CacheOptions.SectionName));
        services.AddSingleton<ISourceCache, RedisSourceCache>();

        // Statistics - singleton: one shared store for the whole app.
        services.AddSingleton<IStatisticsStore, InMemoryStatisticsStore>();

        services.AddHostedService<PerformanceAnomalyDetector>();

        // External APIs - adding a new one = one line here.
        services.AddExternalApi<OpenMeteoClient, OpenMeteoOptions>(OpenMeteoClient.SourceName, OpenMeteoOptions.SectionName, configuration);
        services.AddExternalApi<GitHubClient, GitHubOptions>(GitHubClient.SourceName, GitHubOptions.SectionName, configuration);
        services.AddExternalApi<HackerNewsClient, HackerNewsOptions>(HackerNewsClient.SourceName, HackerNewsOptions.SectionName, configuration);
        services.AddExternalApi<NewsApiClient, NewsApiOptions>(NewsApiClient.SourceName, NewsApiOptions.SectionName, configuration);

        // Auth & persistence - AppDbContext itself is registered in the Api by Aspire (AddNpgsqlDbContext).
        services.AddOptions<JwtOptions>()
                .Bind(configuration.GetSection(JwtOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

        services.Configure<DemoUserOptions>(configuration.GetSection(DemoUserOptions.SectionName));
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddHostedService<DatabaseInitializer>();

        return services;
    }

    private static void AddExternalApi<TClient, TOptions>(
        this IServiceCollection services, string sourceName, string configSection, IConfiguration configuration)
        where TClient : class, IExternalApiClient
        where TOptions : class
    {
        // 1. Bind the client's options section.
        services.Configure<TOptions>(configuration.GetSection(configSection));

        // 2. Typed HttpClient via IHttpClientFactory, with the timing handler in its pipeline.
        //    Retries/timeouts are added to ALL clients by ServiceDefaults (AddStandardResilienceHandler).
        services.AddHttpClient<TClient>()
                .AddHttpMessageHandler(sp => new TimingHandler(
                    sp.GetRequiredService<IStatisticsStore>(),
                    sp.GetRequiredService<TimeProvider>(),
                    sourceName));

        // 3. Expose it as IExternalApiClient so the aggregator receives all of them.
        services.AddTransient<IExternalApiClient>(sp => sp.GetRequiredService<TClient>());
    }
}