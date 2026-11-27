using System.Text.Json;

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

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
