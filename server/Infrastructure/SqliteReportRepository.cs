using IsItCrowded.Application;
using IsItCrowded.Domain;
using Microsoft.Data.Sqlite;

namespace IsItCrowded.Infrastructure;

public sealed class SqliteReportRepository(string databasePath) : IReportRepository
{
    private SqliteConnection OpenConnection() => new(new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString());

    public async Task InitializeAsync()
    {
        await using var connection = OpenConnection();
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

    public async Task<IReadOnlyList<Report>> GetRecentAsync(string placeId, DateTimeOffset cutoff)
    {
        await using var connection = OpenConnection();
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT level, created_at FROM reports WHERE place_id = $id AND created_at >= $cutoff ORDER BY created_at DESC LIMIT 100";
        command.Parameters.AddWithValue("$id", placeId);
        command.Parameters.AddWithValue("$cutoff", cutoff.ToString("O"));
        var reports = new List<Report>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) reports.Add(new Report(reader.GetString(0), reader.GetString(1)));
        return reports;
    }

    public async Task AddAsync(string placeId, Report report)
    {
        await using var connection = OpenConnection();
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO reports(place_id, level, created_at) VALUES ($id, $level, $time)";
        command.Parameters.AddWithValue("$id", placeId);
        command.Parameters.AddWithValue("$level", report.Level);
        command.Parameters.AddWithValue("$time", report.CreatedAt);
        await command.ExecuteNonQueryAsync();
    }
}
