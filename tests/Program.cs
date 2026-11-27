using System.Text.Json;
using IsItCrowded.Infrastructure;
using IsItCrowded.Domain;

var sunday = new { day_info = new { day_int = 6 }, day_raw = Enumerable.Range(0, 24), hour_analysis = new[] { new { hour = 2, intensity_nr = 999 } } };
var monday = new { day_info = new { day_int = 0 }, day_raw = Enumerable.Range(50, 24), hour_analysis = new[] { new { hour = 9, intensity_nr = 999 } } };
using var document = JsonDocument.Parse(JsonSerializer.Serialize(new[] { sunday, monday }));
var hours = ForecastParser.ForDate(document.RootElement, new DateOnly(2026, 11, 30))
    ?? throw new Exception("Expected Monday's forecast.");
Check(hours[0] == 18, "midnight must use Sunday index 18");
Check(hours[2] is null, "Sunday closed status must carry into Monday");
Check(hours[5] == 23, "5 AM must use Sunday index 23");
Check(hours[6] == 50, "6 AM must use Monday index 0");
Check(hours[9] is null, "Monday closed status must be suppressed");
Check(hours[23] == 67, "11 PM must use Monday index 17");
using var incomplete = JsonDocument.Parse(JsonSerializer.Serialize(new[] { monday }));
Check(ForecastParser.ForDate(incomplete.RootElement, new DateOnly(2026, 11, 30)) is null, "missing previous day must not be guessed");
Console.WriteLine("Forecast parser tests passed.");

var database = Path.Combine(Path.GetTempPath(), $"isitcrowded-test-{Guid.NewGuid():N}.db");
try
{
    var repository = new SqliteReportRepository(database);
    await repository.InitializeAsync();
    await repository.InitializeAsync();
    var now = DateTimeOffset.UtcNow;
    await repository.AddAsync("place-a", new Report("quiet", now.AddHours(-3).ToString("O")));
    await repository.AddAsync("place-a", new Report("moderate", now.AddMinutes(-30).ToString("O")));
    await repository.AddAsync("place-b", new Report("crowded", now.ToString("O")));
    var recent = await repository.GetRecentAsync("place-a", now.AddHours(-2));
    Check(recent.Count == 1 && recent[0].Level == "moderate", "reports must retain place and time filtering");
    var reopened = new SqliteReportRepository(database);
    Check((await reopened.GetRecentAsync("place-a", now.AddHours(-2))).Count == 1, "reports must persist after reopening");
    Console.WriteLine("SQLite report repository tests passed.");
}
finally
{
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    File.Delete(database);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
