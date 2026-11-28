using Caixa.Infrastructure;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace SolucaoVerx.Integration.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class IntegrationTestCollection : ICollectionFixture<IntegrationTestFixture>
{
    public const string Name = "Infrastructure integration tests";
}

public sealed class IntegrationTestFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _caixaPostgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("caixa_integration")
        .WithUsername("verx")
        .WithPassword("verx_integration_password")
        .Build();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("verx_integration")
        .WithUsername("verx")
        .WithPassword("verx_integration_password")
        .Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername("verx")
        .WithPassword("verx_integration_password")
        .Build();

    public RabbitMqContainer RabbitMq => _rabbitMq;

    public async Task InitializeAsync() =>
        await Task.WhenAll(_caixaPostgres.StartAsync(), _postgres.StartAsync(), _rabbitMq.StartAsync());

    public async Task<NpgsqlDataSource> CreateCashDataSourceAsync()
    {
        var schema = $"test_{Guid.NewGuid():N}";
        await using var adminDataSource = NpgsqlDataSource.Create(_caixaPostgres.GetConnectionString());
        await using (var connection = await adminDataSource.OpenConnectionAsync())
        await using (var command = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection))
            await command.ExecuteNonQueryAsync();

        var connectionString = new NpgsqlConnectionStringBuilder(_caixaPostgres.GetConnectionString())
        {
            SearchPath = schema
        };
        var dataSource = NpgsqlDataSource.Create(connectionString.ConnectionString);
        await CashflowDatabase.InitializeCaixaAsync(dataSource);
        return dataSource;
    }

    public async Task<NpgsqlDataSource> CreateConsolidationDataSourceAsync()
    {
        var schema = $"test_{Guid.NewGuid():N}";
        await using var adminDataSource = NpgsqlDataSource.Create(_postgres.GetConnectionString());
        await using (var connection = await adminDataSource.OpenConnectionAsync())
        await using (var command = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection))
            await command.ExecuteNonQueryAsync();

        var connectionString = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            SearchPath = schema
        };
        var dataSource = NpgsqlDataSource.Create(connectionString.ConnectionString);
        await CashflowDatabase.InitializeConsolidadoAsync(dataSource);
        return dataSource;
    }

    public async Task DisposeAsync() =>
        await Task.WhenAll(
            _caixaPostgres.DisposeAsync().AsTask(),
            _postgres.DisposeAsync().AsTask(),
            _rabbitMq.DisposeAsync().AsTask());
}
