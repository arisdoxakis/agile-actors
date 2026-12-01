using System.Text.Json.Serialization;
using ApiAggregator.Api.Middleware;
using ApiAggregator.Application;
using ApiAggregator.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Aspire: OpenTelemetry, health checks, service discovery, HttpClient resilience defaults
builder.AddServiceDefaults();

// Redis -> IDistributedCache (connection string "cache" is injected by the AppHost)
builder.AddRedisDistributedCache("cache");

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar - interactive docs
}

app.UseHttpsRedirection();

app.MapControllers();
app.MapDefaultEndpoints();          // /health and /alive (from ServiceDefaults)

app.Run();