using System.Text;
using Npgsql;
using RabbitMQ.Client;

namespace Caixa.Api.Services;

public sealed class OutboxPublisher(
    IConfiguration configuration,
    NpgsqlDataSource dataSource,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private const string ExchangeName = "cash.entries";
    private const string DeadLetterExchangeName = "cash.entries.dead";
    private const string QueueName = "daily-consolidation.entries";
    private const string DeadLetterQueueName = "daily-consolidation.entries.dead";
    private const string RoutingKey = "cash.entry.created";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            Port = int.TryParse(configuration["RabbitMq:Port"], out var port) ? port : 5672,
            UserName = configuration["RabbitMq:UserName"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var connection = factory.CreateConnection();
                using var channel = connection.CreateModel();
                channel.ExchangeDeclare(ExchangeName, ExchangeType.Direct, durable: true);
                channel.ExchangeDeclare(DeadLetterExchangeName, ExchangeType.Direct, durable: true);
                channel.QueueDeclare(
                    QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: new Dictionary<string, object>
                    {
                        ["x-dead-letter-exchange"] = DeadLetterExchangeName
                    });
                channel.QueueDeclare(DeadLetterQueueName, durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind(QueueName, ExchangeName, RoutingKey);
                channel.QueueBind(DeadLetterQueueName, DeadLetterExchangeName, RoutingKey);
                channel.ConfirmSelect();
                logger.LogInformation(
                    "Conexão RabbitMQ estabelecida para a outbox. Exchange {ExchangeName}, routing key {RoutingKey}.",
                    ExchangeName,
                    RoutingKey);

                while (!stoppingToken.IsCancellationRequested)
                {
                    var published = await PublishNextAsync(channel, stoppingToken);
                    if (!published)
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Falha ao publicar a outbox; nova tentativa em cinco segundos.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        logger.LogInformation("Publicador da outbox encerrado.");
    }

    private async Task<bool> PublishNextAsync(IModel channel, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        const string selectSql = """
            SELECT message_id, payload::text
            FROM outbox_messages
            WHERE published_at IS NULL
            ORDER BY created_at
            LIMIT 1
            FOR UPDATE SKIP LOCKED;
            """;

        (Guid MessageId, string Payload)? message = null;
        await using (var command = new NpgsqlCommand(selectSql, connection, transaction))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
                message = (reader.GetGuid(0), reader.GetString(1));
        }

        if (message is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var (messageId, payload) = message.Value;
        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";
        properties.MessageId = messageId.ToString();
        channel.BasicPublish(ExchangeName, RoutingKey, mandatory: true, properties, Encoding.UTF8.GetBytes(payload));
        channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));

        await using (var command = new NpgsqlCommand(
            "UPDATE outbox_messages SET published_at = @publishedAt WHERE message_id = @messageId",
            connection,
            transaction))
        {
            command.Parameters.AddWithValue("publishedAt", DateTimeOffset.UtcNow);
            command.Parameters.AddWithValue("messageId", messageId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Evento {MessageId} publicado.", messageId);
        return true;
    }
}