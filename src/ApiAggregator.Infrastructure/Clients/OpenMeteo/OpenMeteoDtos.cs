using System.Text.Json.Serialization;

namespace ApiAggregator.Infrastructure.Clients.OpenMeteo;

internal sealed record GeocodingResponse(List<GeoLocation>? Results);

internal sealed record GeoLocation(string Name, string? Country, double Latitude, double Longitude);

internal sealed record ForecastResponse(DailyForecast Daily);

internal sealed record DailyForecast(
    List<string> Time,
    [property: JsonPropertyName("weather_code")] List<int?> WeatherCode,
    [property: JsonPropertyName("temperature_2m_max")] List<double?> TemperatureMax,
    [property: JsonPropertyName("temperature_2m_min")] List<double?> TemperatureMin,
    [property: JsonPropertyName("precipitation_sum")] List<double?> PrecipitationSum);