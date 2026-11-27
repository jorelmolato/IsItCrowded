using System.Text.Json;

namespace IsItCrowded.Infrastructure;

public static class ForecastParser
{
    public static int?[]? ForDate(JsonElement analysis, DateOnly date)
    {
        var days = new Dictionary<int, int?[]>();
        foreach (var day in analysis.EnumerateArray())
        {
            if (!day.TryGetProperty("day_info", out var info) || !info.TryGetProperty("day_int", out var dayInt) ||
                !day.TryGetProperty("day_raw", out var raw) || raw.ValueKind != JsonValueKind.Array) continue;
            var values = raw.EnumerateArray().Select(v => v.GetInt32()).ToArray();
            if (values.Length != 24 || values.Any(v => v is < 0 or > 100)) continue;
            var result = values.Select(v => (int?)v).ToArray();
            if (day.TryGetProperty("hour_analysis", out var hourAnalysis) && hourAnalysis.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in hourAnalysis.EnumerateArray())
                {
                    if (entry.TryGetProperty("hour", out var hour) && entry.TryGetProperty("intensity_nr", out var intensity) &&
                        hour.TryGetInt32(out var h) && h is >= 0 and <= 23 &&
                        intensity.TryGetInt32(out var level) && level == 999)
                        result[(h + 18) % 24] = null;
                }
            }
            days[dayInt.GetInt32()] = result;
        }
        var current = ((int)date.DayOfWeek + 6) % 7;
        var previous = (current + 6) % 7;
        if (!days.TryGetValue(current, out var today) || !days.TryGetValue(previous, out var yesterday))
            return null;
        return Enumerable.Range(0, 24).Select(h => h < 6 ? yesterday[h + 18] : today[h - 6]).ToArray();
    }
}
