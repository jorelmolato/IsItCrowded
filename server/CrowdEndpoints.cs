using System.Globalization;
using IsItCrowded.Application;

public static class CrowdEndpoints
{
    public static void MapCrowdEndpoints(this WebApplication app)
    {
        app.MapGet("/api/places", async (string? q, CrowdService service) =>
        {
            q = q?.Trim() ?? "";
            if (q.Length > 80) return Results.BadRequest(new { error = "Search must be 80 characters or fewer." });
            try
            {
                return Results.Ok(await service.SearchPlacesAsync(q));
            }
            catch (ProviderException ex)
            {
                return Results.Problem(ex.Message, statusCode: 502);
            }
        });

        app.MapGet("/api/forecast/{placeId}", async (string placeId, string? date, CrowdService service) =>
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var selectedDate))
                return Results.BadRequest(new { error = "Use a date in YYYY-MM-DD format." });
            if (placeId.Length > 200) return Results.BadRequest(new { error = "Invalid place ID." });
            try
            {
                return Results.Ok(await service.GetForecastAsync(placeId, selectedDate));
            }
            catch (ProviderException ex)
            {
                return Results.Problem(ex.Message, statusCode: 502);
            }
        });

        app.MapGet("/api/reports/{placeId}", async (string placeId, CrowdService service) =>
        {
            if (placeId.Length > 200) return Results.BadRequest(new { error = "Invalid place ID." });
            return Results.Ok(await service.GetReportsAsync(placeId));
        });

        app.MapPost("/api/reports/{placeId}", async (string placeId, ReportInput input, CrowdService service) =>
        {
            if (placeId.Length is < 1 or > 200 || input.Level is not ("quiet" or "moderate" or "crowded"))
                return Results.BadRequest(new { error = "Provide a valid place and crowd level." });
            return Results.Ok(await service.AddReportAsync(placeId, input.Level));
        }).RequireRateLimiting("reports");
    }

    private record ReportInput(string? Level);
}
