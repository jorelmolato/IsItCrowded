using System.Text.Json;
using IsItCrowded.Application;
using IsItCrowded.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IsItCrowded.Infrastructure;

public sealed class BestTimeForecastProvider(IHttpClientFactory clients, IConfiguration config, ILogger<BestTimeForecastProvider> logger) : IForecastProvider
{
    public async Task<Forecast> GetAsync(string placeId, DateOnly date)
    {
        var key = config["BestTime:PublicKey"];
        if (string.IsNullOrWhiteSpace(key) && DemoData.Places.Any(p => p.Id == placeId))
        {
            var seed = Array.FindIndex(DemoData.Places, p => p.Id == placeId);
            var hours = Enumerable.Range(0, 24).Select(hour => hour < 8 || hour > 21 ? (int?)null :
                Math.Clamp(25 + (int)(45 * Math.Exp(-Math.Pow((hour - (14 + seed % 3)) / 3.5, 2))) +
                    (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 15 : 0) + seed * 3, 0, 100)).ToArray();
            return new Forecast("Demo", hours, null);
        }
        var venueId = config[$"BestTime:Venues:{placeId}"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(venueId))
            return new Forecast("Unavailable", null, null);

        try
        {
            var url = $"https://besttime.app/api/v1/forecasts/week?api_key_public={Uri.EscapeDataString(key)}&venue_id={Uri.EscapeDataString(venueId)}";
            using var response = await clients.CreateClient().GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("BestTime returned HTTP {Status}", (int)response.StatusCode);
                throw new ProviderException("BestTime is unavailable. Check your key, venue mapping, and account.");
            }
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;
            if (!root.TryGetProperty("status", out var status) || !string.Equals(status.GetString(), "OK", StringComparison.OrdinalIgnoreCase) ||
                !root.TryGetProperty("analysis", out var analysis) || analysis.ValueKind != JsonValueKind.Array)
                throw new ProviderException("BestTime did not return a forecast for this venue.");
            var hours = ForecastParser.ForDate(analysis, date);
            if (hours is null)
                throw new ProviderException("BestTime returned an incomplete weekly forecast.");
            string? updatedAt = null;
            if (root.TryGetProperty("epoch_analysis", out var epoch) &&
                long.TryParse(epoch.ToString(), out var seconds) && seconds is >= 0 and <= 253402300799)
                updatedAt = DateTimeOffset.FromUnixTimeSeconds(seconds).ToString("O");
            return new Forecast("BestTime", hours, updatedAt);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException or OverflowException)
        {
            logger.LogWarning("BestTime request failed: {ErrorType}", ex.GetType().Name);
            throw new ProviderException("BestTime could not be reached or returned invalid data.");
        }
    }
}
