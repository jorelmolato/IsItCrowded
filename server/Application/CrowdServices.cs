using IsItCrowded.Domain;

namespace IsItCrowded.Application;

public interface IPlaceProvider
{
    Task<PlaceSearch> SearchAsync(string query);
}

public interface IForecastProvider
{
    Task<Forecast> GetAsync(string placeId, DateOnly date);
}

public interface IReportRepository
{
    Task<IReadOnlyList<Report>> GetRecentAsync(string placeId, DateTimeOffset cutoff);
    Task AddAsync(string placeId, Report report);
}

public sealed class ProviderException(string message) : Exception(message);

public sealed class CrowdService(IPlaceProvider places, IForecastProvider forecasts, IReportRepository reports)
{
    public Task<PlaceSearch> SearchPlacesAsync(string query) => places.SearchAsync(query);
    public Task<Forecast> GetForecastAsync(string placeId, DateOnly date) => forecasts.GetAsync(placeId, date);
    public Task<IReadOnlyList<Report>> GetReportsAsync(string placeId) => reports.GetRecentAsync(placeId, DateTimeOffset.UtcNow.AddHours(-2));

    public async Task<Report> AddReportAsync(string placeId, string level)
    {
        var report = new Report(level, DateTimeOffset.UtcNow.ToString("O"));
        await reports.AddAsync(placeId, report);
        return report;
    }
}
