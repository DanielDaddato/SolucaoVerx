using Npgsql;

namespace Caixa.Infrastructure;

public static class CashflowDatabase
{
    private const string CaixaSchema = """
        CREATE TABLE IF NOT EXISTS cash_entries (
            entry_id UUID PRIMARY KEY,
            entry_type VARCHAR(10) NOT NULL CHECK (entry_type IN ('Credit', 'Debit')),
            amount NUMERIC(18, 2) NOT NULL CHECK (amount > 0),
            entry_date DATE NOT NULL,
            description VARCHAR(250) NOT NULL,
            created_at TIMESTAMPTZ NOT NULL
        );

        ALTER TABLE cash_entries
            DROP COLUMN IF EXISTS idempotency_key;

        DROP INDEX IF EXISTS ux_cash_entries_sale_order_id;

        CREATE INDEX IF NOT EXISTS ix_cash_entries_entry_date
            ON cash_entries (entry_date, created_at);

        CREATE TABLE IF NOT EXISTS outbox_messages (
            message_id UUID PRIMARY KEY,
            event_type VARCHAR(100) NOT NULL,
            payload JSONB NOT NULL,
            created_at TIMESTAMPTZ NOT NULL,
            published_at TIMESTAMPTZ NULL
        );

        CREATE INDEX IF NOT EXISTS ix_outbox_messages_unpublished
            ON outbox_messages (created_at)
            WHERE published_at IS NULL;
        """;

    private const string ConsolidadoSchema = """
        CREATE TABLE IF NOT EXISTS daily_consolidations (
            entry_date DATE PRIMARY KEY,
            credit_total NUMERIC(18, 2) NOT NULL,
            debit_total NUMERIC(18, 2) NOT NULL,
            balance NUMERIC(18, 2) NOT NULL,
            entry_count BIGINT NOT NULL,
            updated_at TIMESTAMPTZ NOT NULL
        );

        CREATE TABLE IF NOT EXISTS processed_messages (
            message_id UUID PRIMARY KEY,
            processed_at TIMESTAMPTZ NOT NULL
        );
        """;

    public static async Task InitializeCaixaAsync(
        NpgsqlDataSource dataSource,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(CaixaSchema, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public static async Task InitializeConsolidadoAsync(
        NpgsqlDataSource dataSource,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(ConsolidadoSchema, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}