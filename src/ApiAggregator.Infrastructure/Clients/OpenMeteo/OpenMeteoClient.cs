using System.Globalization;
using System.Net.Http.Json;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Clients.OpenMeteo;

public sealed class OpenMeteoClient(HttpClient httpClient, IOptions<OpenMeteoOptions> options) : IExternalApiClient
{
    public const string SourceName = "openmeteo";
    private readonly OpenMeteoOptions _options = options.Value;

    public string Name => SourceName;

    // Weather depends only on the city, not the keyword.
    public string GetCacheKey(AggregationQuery query) => $"{SourceName}:{query.City.Trim().ToLowerInvariant()}";

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(AggregationQuery query, CancellationToken cancellationToken)
    {
        var location = await GeocodeAsync(query.City, cancellationToken);
        if (location is null)
            return []; // unknown city is "no data", not a failure

        var url = string.Create(CultureInfo.InvariantCulture,
            $"{_options.ForecastUrl}?latitude={location.Latitude}&longitude={location.Longitude}" +
            $"&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum" +
            $"&timezone=auto&forecast_days={_options.ForecastDays}");

        var forecast = await httpClient.GetFromJsonAsync<ForecastResponse>(url, cancellationToken)
                       ?? throw new InvalidOperationException("Open-Meteo returned an empty forecast.");

        return Map(location, forecast.Daily);
    }

    private async Task<GeoLocation?> GeocodeAsync(string city, CancellationToken cancellationToken)
    {
        var url = $"{_options.GeocodingUrl}?name={Uri.EscapeDataString(city.Trim())}&count=1";
        var response = await httpClient.GetFromJsonAsync<GeocodingResponse>(url, cancellationToken);
        return response?.Results?.FirstOrDefault();
    }

    private static List<AggregatedItem> Map(GeoLocation location, DailyForecast daily)
    {
        var count = daily.Time.Count;

        return daily.Time.Select((day, i) =>
        {
            var max = daily.TemperatureMax.ElementAtOrDefault(i);
            var min = daily.TemperatureMin.ElementAtOrDefault(i);
            var rain = daily.PrecipitationSum.ElementAtOrDefault(i);
            var date = DateOnly.Parse(day, CultureInfo.InvariantCulture);

            return new AggregatedItem
            {
                Source = SourceName,
                Category = ItemCategories.Weather,
                Title = string.Create(CultureInfo.InvariantCulture,
                    $"{location.Name}: {Describe(daily.WeatherCode.ElementAtOrDefault(i))}, {min:0}–{max:0}°C"),
                Description = string.Create(CultureInfo.InvariantCulture, $"Precipitation: {rain:0.#} mm"),
                PublishedAt = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                Relevance = 1.0 - (double)i / count, // today = 1.0, further days less relevant
                Metadata = new Dictionary<string, string>
                {
                    ["country"] = location.Country ?? "",
                    ["tempMax"] = max?.ToString(CultureInfo.InvariantCulture) ?? "",
                    ["tempMin"] = min?.ToString(CultureInfo.InvariantCulture) ?? "",
                    ["precipitationMm"] = rain?.ToString(CultureInfo.InvariantCulture) ?? ""
                }
            };
        }).ToList();
    }

    // WMO weather interpretation codes (subset), see Open-Meteo docs.
    private static string Describe(int? code) => code switch
    {
        0 => "Καθαρός ουρανός",
        1 or 2 or 3 => "Συννεφιά",
        45 or 48 => "Ομίχλη",
        >= 51 and <= 57 => "Βροχή",
        >= 61 and <= 67 => "Βροχή",
        >= 71 and <= 77 => "Χιόνι",
        >= 80 and <= 82 => "Βροχοπτώσεις",
        85 or 86 => "Χιονόπτωσεις",
        >= 95 and <= 99 => "Καταιγισμός",
        _ => "Άγνωστος καιρός"
    };
}