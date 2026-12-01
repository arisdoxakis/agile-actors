namespace ApiAggregator.Infrastructure.Clients.OpenMeteo;

public sealed class OpenMeteoOptions
{
    public const string SectionName = "ExternalApis:OpenMeteo";

    public string GeocodingUrl { get; init; } = "https://geocoding-api.open-meteo.com/v1/search";
    public string ForecastUrl { get; init; } = "https://api.open-meteo.com/v1/forecast";
    public int ForecastDays { get; init; } = 7;
}