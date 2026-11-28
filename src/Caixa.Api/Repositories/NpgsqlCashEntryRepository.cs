using System.Text.Json;
using System.Text.Json.Serialization;
using Caixa.Api.Models;
using Caixa.Core.Contracts;
using Caixa.Core.Domain;
using Npgsql;
using NpgsqlTypes;

namespace Caixa.Api.Repositories;

public sealed class NpgsqlCashEntryRepository(NpgsqlDataSource dataSource) : ICashEntryRepository
{
    private static readonly JsonSerializerOptions EventJsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<CashEntryResponse> RegisterAsync(
        CashEntry entry,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        const string insertEntry = """
            INSERT INTO cash_entries
                (entry_id, entry_type, amount, entry_date, description, created_at)
            VALUES
                (@id, @type, @amount, @date, @description, @createdAt)
            RETURNING entry_id, entry_type, amount, entry_date, description, created_at;
            """;

        CashEntryResponse response;
        await using (var command = new NpgsqlCommand(insertEntry, connection, transaction))
        {
            command.Parameters.AddWithValue("id", entry.Id);
            command.Parameters.AddWithValue("type", entry.Type.ToString());
            command.Parameters.AddWithValue("amount", entry.Amount);
            command.Parameters.AddWithValue("date", entry.EntryDate);
            command.Parameters.AddWithValue("description", entry.Description);
            command.Parameters.AddWithValue("createdAt", entry.CreatedAt);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidOperationException("O banco não retornou o lançamento recém-criado.");

            response = ReadEntry(reader);
        }

        var message = new CashEntryCreated(
            response.Id,
            response.Id,
            response.Type,
            response.Amount,
            response.EntryDate,
            response.Description,
            response.CreatedAt);
        const string insertOutbox = """
            INSERT INTO outbox_messages (message_id, event_type, payload, created_at)
            VALUES (@messageId, 'CashEntryCreated', @payload, @createdAt);
            """;

        await using (var command = new NpgsqlCommand(insertOutbox, connection, transaction))
        {
            command.Parameters.AddWithValue("messageId", message.MessageId);
            command.Parameters.Add(new NpgsqlParameter("payload", NpgsqlDbType.Jsonb)
            {
                Value = JsonSerializer.Serialize(message, EventJsonOptions)
            });
            command.Parameters.AddWithValue("createdAt", message.CreatedAt);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<CashEntryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT entry_id, entry_type, amount, entry_date, description, created_at
            FROM cash_entries
            WHERE entry_id = @id;
            """;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadEntry(reader) : null;
    }

    public async Task<IReadOnlyList<CashEntryResponse>> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT entry_id, entry_type, amount, entry_date, description, created_at
            FROM cash_entries
            WHERE entry_date = @date
            ORDER BY created_at, entry_id;
            """;

        var entries = new List<CashEntryResponse>();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("date", date);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            entries.Add(ReadEntry(reader));

        return entries;
    }

    private static CashEntryResponse ReadEntry(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        Enum.Parse<CashEntryType>(reader.GetString(1)),
        reader.GetDecimal(2),
        reader.GetFieldValue<DateOnly>(3),
        reader.GetString(4),
        reader.GetFieldValue<DateTimeOffset>(5));
}
