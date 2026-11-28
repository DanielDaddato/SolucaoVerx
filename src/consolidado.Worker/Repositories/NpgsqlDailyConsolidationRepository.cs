using Caixa.Core.Contracts;
using Caixa.Core.Domain;
using Npgsql;

namespace consolidado.Worker.Repositories;

public sealed class NpgsqlDailyConsolidationRepository(NpgsqlDataSource dataSource)
    : IDailyConsolidationRepository
{
    public async Task<bool> ApplyAsync(
        CashEntryCreated message,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var command = new NpgsqlCommand(
            "INSERT INTO processed_messages (message_id, processed_at) VALUES (@id, @processedAt) ON CONFLICT DO NOTHING",
            connection,
            transaction))
        {
            command.Parameters.AddWithValue("id", message.MessageId);
            command.Parameters.AddWithValue("processedAt", DateTimeOffset.UtcNow);
            var inserted = await command.ExecuteNonQueryAsync(cancellationToken);
            if (inserted == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                return false;
            }
        }

        const string upsert = """
            INSERT INTO daily_consolidations
                (entry_date, credit_total, debit_total, balance, entry_count, updated_at)
            VALUES
                (@date, @credit, @debit, @balance, 1, @updatedAt)
            ON CONFLICT (entry_date) DO UPDATE SET
                credit_total = daily_consolidations.credit_total + EXCLUDED.credit_total,
                debit_total = daily_consolidations.debit_total + EXCLUDED.debit_total,
                balance = daily_consolidations.balance + EXCLUDED.balance,
                entry_count = daily_consolidations.entry_count + 1,
                updated_at = EXCLUDED.updated_at;
            """;

        var credit = message.Type == CashEntryType.Credit ? message.Amount : 0m;
        var debit = message.Type == CashEntryType.Debit ? message.Amount : 0m;
        await using (var command = new NpgsqlCommand(upsert, connection, transaction))
        {
            command.Parameters.AddWithValue("date", message.EntryDate);
            command.Parameters.AddWithValue("credit", credit);
            command.Parameters.AddWithValue("debit", debit);
            command.Parameters.AddWithValue("balance", credit - debit);
            command.Parameters.AddWithValue("updatedAt", DateTimeOffset.UtcNow);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
