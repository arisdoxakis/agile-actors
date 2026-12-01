var builder = DistributedApplication.CreateBuilder(args);

// Redis: fresh cache + long-lived "last known good" fallback entries
var cache = builder.AddRedis("cache")
                   .WithRedisInsight();

// Postgres: users for JWT auth (+ optional stats snapshots)
var postgres = builder.AddPostgres("postgres")
                      .WithDataVolume()
                      .WithPgAdmin();

var db = postgres.AddDatabase("aggregatordb");

builder.AddDotnetProject("api", "../ApiAggregator.Api/ApiAggregator.Api.csproj")
       .WithReference(cache).WaitFor(cache)
       .WithReference(db).WaitFor(db);

builder.Build().Run();