using System.Text.Json;
using System.Text.Json.Serialization;
using Caixa.Core.Contracts;
using consolidado.Worker.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace consolidado.Worker;

public sealed class DailyConsolidationConsumer(
    IConfiguration configuration,
    IDailyConsolidationService consolidationService,
    ILogger<DailyConsolidationConsumer> logger) : BackgroundService
{
    private const string ExchangeName = "cash.entries";
    private const string DeadLetterExchangeName = "cash.entries.dead";
    private const string QueueName = "daily-consolidation.entries";
    private const string RoutingKey = "cash.entry.created";

    private static readonly JsonSerializerOptions EventJsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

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
                channel.QueueDeclare("daily-consolidation.entries.dead", durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind(QueueName, ExchangeName, RoutingKey);
                channel.QueueBind("daily-consolidation.entries.dead", DeadLetterExchangeName, RoutingKey);
                channel.BasicQos(prefetchSize: 0, prefetchCount: 10, global: false);

                var consumer = new EventingBasicConsumer(channel);
                consumer.Received += (_, eventArgs) => ProcessMessage(channel, eventArgs, stoppingToken);
                channel.BasicConsume(QueueName, autoAck: false, consumer: consumer);
                logger.LogInformation("Consumindo eventos da fila {QueueName}.", QueueName);

                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Falha no consumidor RabbitMQ; nova tentativa em cinco segundos.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        logger.LogInformation("Consumidor de consolidação encerrado.");
    }

    private void ProcessMessage(IModel channel, BasicDeliverEventArgs eventArgs, CancellationToken stoppingToken)
    {
        try
        {
            var message = JsonSerializer.Deserialize<CashEntryCreated>(eventArgs.Body.Span, EventJsonOptions)
                ?? throw new JsonException("O evento recebido está vazio.");

            consolidationService.ApplyAsync(message, stoppingToken).GetAwaiter().GetResult();
            channel.BasicAck(eventArgs.DeliveryTag, multiple: false);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(
                exception,
                "Evento {MessageId} inválido enviado à fila de mensagens mortas.",
                eventArgs.BasicProperties.MessageId);
            channel.BasicNack(eventArgs.DeliveryTag, multiple: false, requeue: false);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Falha ao consolidar evento {MessageId}; mensagem será reprocessada.", eventArgs.BasicProperties.MessageId);
            channel.BasicNack(eventArgs.DeliveryTag, multiple: false, requeue: true);
        }
    }

}