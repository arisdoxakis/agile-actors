var builder = DistributedApplication.CreateBuilder(args);

// Redis: fresh cache + long-lived "last known good" fallback entries
var cache = builder.AddRedis("cache")
                   .WithRedisInsight();

// Postgres: users for JWT auth (+ optional stats snapshots)
var postgres = builder.AddPostgres("postgres")
                      .WithDataVolume()
                      .WithPgAdmin();

var db = postgres.AddDatabase("aggregatordb");

// Secret - set once with:
// dotnet user-secrets set "Parameters:newsapi-key" "<key>" --project src/ApiAggregator.AppHost
var newsApiKey = builder.AddParameter("newsapi-key", secret: true);

builder.AddDotnetProject("api", "../ApiAggregator.Api/ApiAggregator.Api.csproj")
       .WithReference(cache).WaitFor(cache)
       .WithReference(db).WaitFor(db)
       .WithEnvironment("ExternalApis__NewsApi__ApiKey", newsApiKey);

builder.Build().Run();

// dotnet user-secrets set "Parameters:newsapi-key" "<your-key>" --project src/ApiAggregator.AppHost