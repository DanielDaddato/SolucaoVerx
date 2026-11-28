using Consolidado.Api.Models;
using Npgsql;

namespace Consolidado.Api.Repositories;

public sealed class NpgsqlDailyReportRepository(NpgsqlDataSource dataSource) : IDailyReportRepository
{
    public async Task<DailyReportResponse?> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT entry_date, credit_total, debit_total, balance, entry_count, updated_at
            FROM daily_consolidations
            WHERE entry_date = @date;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("date", date);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ReadResponse(reader)
            : null;
    }

    public async Task<IReadOnlyList<DailyReportResponse>> GetRangeAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT entry_date, credit_total, debit_total, balance, entry_count, updated_at
            FROM daily_consolidations
            WHERE entry_date BETWEEN @from AND @to
            ORDER BY entry_date;
            """;

        var reports = new List<DailyReportResponse>();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("from", from);
        command.Parameters.AddWithValue("to", to);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            reports.Add(ReadResponse(reader));

        return reports;
    }

    private static DailyReportResponse ReadResponse(NpgsqlDataReader reader) => new(
        reader.GetFieldValue<DateOnly>(0),
        reader.GetDecimal(1),
        reader.GetDecimal(2),
        reader.GetDecimal(3),
        reader.GetInt64(4),
        reader.GetFieldValue<DateTimeOffset>(5));
}
