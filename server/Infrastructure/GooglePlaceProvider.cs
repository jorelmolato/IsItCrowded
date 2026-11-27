using System.Net.Http.Json;
using System.Text.Json;
using IsItCrowded.Application;
using IsItCrowded.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IsItCrowded.Infrastructure;

public sealed class GooglePlaceProvider(IHttpClientFactory clients, IConfiguration config, ILogger<GooglePlaceProvider> logger) : IPlaceProvider
{
    public async Task<PlaceSearch> SearchAsync(string query)
    {
        var key = config["GooglePlaces:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            return new PlaceSearch("Demo", DemoData.Places.Where(p => p.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray());

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:searchText");
            request.Headers.Add("X-Goog-Api-Key", key);
            request.Headers.Add("X-Goog-FieldMask", "places.id,places.displayName,places.formattedAddress,places.primaryTypeDisplayName,places.googleMapsUri");
            request.Content = JsonContent.Create(new { textQuery = $"{(query.Length == 0 ? "attractions and restaurants" : query)} in Nuvali Laguna Philippines", maxResultCount = 12 });
            using var response = await clients.CreateClient().SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Google Places returned HTTP {Status}", (int)response.StatusCode);
                throw new ProviderException("Google Places is unavailable. Check your API configuration and billing.");
            }
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var places = json.RootElement.TryGetProperty("places", out var items)
                ? items.EnumerateArray().Where(x => x.TryGetProperty("id", out _) && x.TryGetProperty("displayName", out _))
                    .Select(x => new Place(
                        x.GetProperty("id").GetString()!,
                        x.GetProperty("displayName").GetProperty("text").GetString() ?? "Unnamed place",
                        x.TryGetProperty("formattedAddress", out var address) ? address.GetString() ?? "" : "",
                        x.TryGetProperty("primaryTypeDisplayName", out var type) && type.TryGetProperty("text", out var text) ? text.GetString() ?? "Place" : "Place",
                        "Google Maps",
                        x.TryGetProperty("googleMapsUri", out var url) ? url.GetString() : null)).ToArray()
                : Array.Empty<Place>();
            return new PlaceSearch("Google Maps", places);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Google Places request failed: {ErrorType}", ex.GetType().Name);
            throw new ProviderException("Google Places could not be reached or returned invalid data.");
        }
    }
}
