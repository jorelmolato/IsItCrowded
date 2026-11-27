using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
builder.Services.AddHttpClient();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("reports", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(10);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
});

var app = builder.Build();
var database = Path.Combine(app.Environment.ContentRootPath, "crowds.db");
await using (var connection = new SqliteConnection($"Data Source={database}"))
{
    await connection.OpenAsync();
    var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE IF NOT EXISTS reports (
            id INTEGER PRIMARY KEY,
            place_id TEXT NOT NULL,
            level TEXT NOT NULL,
            created_at TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_reports_place_time ON reports(place_id, created_at);
        """;
    await command.ExecuteNonQueryAsync();
}

app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();

var demoPlaces = new[]
{
    new Place("demo-solenad", "Solenad", "Nuvali, Santa Rosa, Laguna", "Shopping & dining", "Demo"),
    new Place("demo-lakeside", "Nuvali Lakeside", "Nuvali, Santa Rosa, Laguna", "Outdoors", "Demo"),
    new Place("demo-republ1c", "Republ1c Wakepark", "Nuvali, Calamba, Laguna", "Activities", "Demo"),
    new Place("demo-monochrome", "The Monochrome", "Nuvali, Santa Rosa, Laguna", "Events", "Demo")
};

app.MapGet("/api/places", async (string? q, IHttpClientFactory clients, IConfiguration config, ILogger<Program> logger) =>
{
    q = q?.Trim() ?? "";
    if (q.Length > 80) return Results.BadRequest(new { error = "Search must be 80 characters or fewer." });
    var key = config["GooglePlaces:ApiKey"];
    if (string.IsNullOrWhiteSpace(key))
        return Results.Ok(new { source = "Demo", places = demoPlaces.Where(p => p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToArray() });

    try
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:searchText");
        request.Headers.Add("X-Goog-Api-Key", key);
        request.Headers.Add("X-Goog-FieldMask", "places.id,places.displayName,places.formattedAddress,places.primaryTypeDisplayName,places.googleMapsUri");
        request.Content = JsonContent.Create(new { textQuery = $"{(q.Length == 0 ? "attractions and restaurants" : q)} in Nuvali Laguna Philippines", maxResultCount = 12 });
        using var response = await clients.CreateClient().SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Google Places returned HTTP {Status}", (int)response.StatusCode);
            return Results.Problem("Google Places is unavailable. Check your API configuration and billing.", statusCode: 502);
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
        return Results.Ok(new { source = "Google Maps", places });
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
        logger.LogWarning("Google Places request failed: {ErrorType}", ex.GetType().Name);
        return Results.Problem("Google Places could not be reached or returned invalid data.", statusCode: 502);
    }
});

app.MapGet("/api/forecast/{placeId}", async (string placeId, string? date, IHttpClientFactory clients, IConfiguration config, ILogger<Program> logger) =>
{
    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var selectedDate))
        return Results.BadRequest(new { error = "Use a date in YYYY-MM-DD format." });
    if (placeId.Length > 200) return Results.BadRequest(new { error = "Invalid place ID." });

    var key = config["BestTime:PublicKey"];
    if (string.IsNullOrWhiteSpace(key) && demoPlaces.Any(p => p.Id == placeId))
    {
        var seed = Array.FindIndex(demoPlaces, p => p.Id == placeId);
        var hours = Enumerable.Range(0, 24).Select(hour => hour < 8 || hour > 21 ? (int?)null :
            Math.Clamp(25 + (int)(45 * Math.Exp(-Math.Pow((hour - (14 + seed % 3)) / 3.5, 2))) +
                (selectedDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 15 : 0) + seed * 3, 0, 100)).ToArray();
        return Results.Ok(new Forecast("Demo", hours, null));
    }
    var venueId = config[$"BestTime:Venues:{placeId}"];
    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(venueId))
        return Results.Ok(new { source = "Unavailable", hours = (int[]?)null, updatedAt = (string?)null });

    try
    {
        var url = $"https://besttime.app/api/v1/forecasts/week?api_key_public={Uri.EscapeDataString(key)}&venue_id={Uri.EscapeDataString(venueId)}";
        using var response = await clients.CreateClient().GetAsync(url);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("BestTime returned HTTP {Status}", (int)response.StatusCode);
            return Results.Problem("BestTime is unavailable. Check your key, venue mapping, and account.", statusCode: 502);
        }
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        if (!root.TryGetProperty("status", out var status) || !string.Equals(status.GetString(), "OK", StringComparison.OrdinalIgnoreCase) ||
            !root.TryGetProperty("analysis", out var analysis) || analysis.ValueKind != JsonValueKind.Array)
            return Results.Problem("BestTime did not return a forecast for this venue.", statusCode: 502);
        var hours = ForecastParser.ForDate(analysis, selectedDate);
        if (hours is null)
            return Results.Problem("BestTime returned an incomplete weekly forecast.", statusCode: 502);
        string? updatedAt = null;
        if (root.TryGetProperty("epoch_analysis", out var epoch) &&
            long.TryParse(epoch.ToString(), out var seconds) && seconds is >= 0 and <= 253402300799)
            updatedAt = DateTimeOffset.FromUnixTimeSeconds(seconds).ToString("O");
        return Results.Ok(new Forecast("BestTime", hours, updatedAt));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException or OverflowException)
    {
        logger.LogWarning("BestTime request failed: {ErrorType}", ex.GetType().Name);
        return Results.Problem("BestTime could not be reached or returned invalid data.", statusCode: 502);
    }
});

app.MapGet("/api/reports/{placeId}", async (string placeId) =>
{
    if (placeId.Length > 200) return Results.BadRequest(new { error = "Invalid place ID." });
    await using var connection = new SqliteConnection($"Data Source={database}");
    await connection.OpenAsync();
    var command = connection.CreateCommand();
    command.CommandText = "SELECT level, created_at FROM reports WHERE place_id = $id AND created_at >= $cutoff ORDER BY created_at DESC LIMIT 100";
    command.Parameters.AddWithValue("$id", placeId);
    command.Parameters.AddWithValue("$cutoff", DateTimeOffset.UtcNow.AddHours(-2).ToString("O"));
    var reports = new List<Report>();
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync()) reports.Add(new Report(reader.GetString(0), reader.GetString(1)));
    return Results.Ok(reports);
});

app.MapPost("/api/reports/{placeId}", async (string placeId, ReportInput input) =>
{
    if (placeId.Length is < 1 or > 200 || input.Level is not ("quiet" or "moderate" or "crowded"))
        return Results.BadRequest(new { error = "Provide a valid place and crowd level." });
    await using var connection = new SqliteConnection($"Data Source={database}");
    await connection.OpenAsync();
    var command = connection.CreateCommand();
    command.CommandText = "INSERT INTO reports(place_id, level, created_at) VALUES ($id, $level, $time)";
    command.Parameters.AddWithValue("$id", placeId);
    command.Parameters.AddWithValue("$level", input.Level);
    var time = DateTimeOffset.UtcNow.ToString("O");
    command.Parameters.AddWithValue("$time", time);
    await command.ExecuteNonQueryAsync();
    return Results.Ok(new Report(input.Level, time));
}).RequireRateLimiting("reports");

app.MapFallbackToFile("index.html");
app.Run();

record Place(string Id, string Name, string Address, string Category, string Source, string? MapsUrl = null);
record Forecast(string Source, int?[] Hours, string? UpdatedAt);
record Report(string Level, string CreatedAt);
record ReportInput(string? Level);
