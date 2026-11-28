using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Caixa.Core.Contracts;
using Caixa.Core.Domain;
using consolidado.Worker;
using consolidado.Worker.Repositories;
using consolidado.Worker.Services;
using Consolidado.Api.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace SolucaoVerx.Integration.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class RabbitMqConsumerIntegrationTests(IntegrationTestFixture fixture)
{
    private static readonly JsonSerializerOptions EventJsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GivenPublishedMessages_WhenConsumed_ThenPersistsValidEventAndDeadLettersInvalidEvent()
    {
        await using var dataSource = await fixture.CreateConsolidationDataSourceAsync();
        var rabbitMqUri = new Uri(fixture.RabbitMq.GetConnectionString());
        var connectionFactory = new ConnectionFactory
        {
            Uri = rabbitMqUri
        };
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMq:HostName"] = rabbitMqUri.Host,
            ["RabbitMq:Port"] = rabbitMqUri.Port.ToString(),
            ["RabbitMq:UserName"] = "verx",
            ["RabbitMq:Password"] = "verx_integration_password"
        });
        builder.Services.AddSingleton(dataSource);
        builder.Services.AddSingleton<IDailyConsolidationRepository, NpgsqlDailyConsolidationRepository>();
        builder.Services.AddSingleton<IDailyConsolidationService, DailyConsolidationService>();
        builder.Services.AddHostedService<DailyConsolidationConsumer>();

        using var host = builder.Build();
        await host.StartAsync();

        try
        {
            await WaitForQueueAsync(connectionFactory);
            using var connection = connectionFactory.CreateConnection();
            using var channel = connection.CreateModel();
            var reportRepository = new NpgsqlDailyReportRepository(dataSource);
            var date = new DateOnly(2026, 11, 28);
            var message = CreateMessage(Guid.NewGuid(), CashEntryType.Credit, 85.75m, date);

            Publish(channel, message);

            var report = await WaitForReportAsync(reportRepository, date);
            Assert.Equal(85.75m, report.Credits);
            Assert.Equal(85.75m, report.Balance);
            Assert.Equal(1L, report.EntryCount);

            var invalidMessage = CreateMessage(Guid.NewGuid(), (CashEntryType)999, 10m, date);
            Publish(channel, invalidMessage);

            var deadLetter = await WaitForDeadLetterAsync(channel);
            Assert.Equal(invalidMessage.MessageId.ToString(), deadLetter.BasicProperties.MessageId);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    private static void Publish(IModel channel, CashEntryCreated message)
    {
        var properties = channel.CreateBasicProperties();
        properties.MessageId = message.MessageId.ToString();
        properties.ContentType = "application/json";
        channel.BasicPublish(
            "cash.entries",
            "cash.entry.created",
            mandatory: true,
            properties,
            JsonSerializer.SerializeToUtf8Bytes(message, EventJsonOptions));
    }

    private static async Task<Consolidado.Api.Models.DailyReportResponse> WaitForReportAsync(
        NpgsqlDailyReportRepository repository,
        DateOnly date)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < TimeSpan.FromSeconds(20))
        {
            var report = await repository.GetByDateAsync(date, CancellationToken.None);
            if (report is not null)
                return report;

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        throw new TimeoutException("O Worker não consolidou a mensagem recebida do RabbitMQ.");
    }

    private static async Task WaitForQueueAsync(ConnectionFactory connectionFactory)
    {
        using var connection = connectionFactory.CreateConnection();
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < TimeSpan.FromSeconds(20))
        {
            using var channel = connection.CreateModel();
            try
            {
                channel.QueueDeclarePassive("daily-consolidation.entries");
                return;
            }
            catch (OperationInterruptedException exception) when (exception.ShutdownReason?.ReplyCode == 404)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100));
            }
        }

        throw new TimeoutException("O Worker não declarou a fila de consolidação no RabbitMQ.");
    }

    private static async Task<BasicGetResult> WaitForDeadLetterAsync(IModel channel)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < TimeSpan.FromSeconds(20))
        {
            var message = channel.BasicGet("daily-consolidation.entries.dead", autoAck: true);
            if (message is not null)
                return message;

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        throw new TimeoutException("A mensagem inválida não foi encaminhada à fila de mensagens mortas.");
    }

    private static CashEntryCreated CreateMessage(
        Guid messageId,
        CashEntryType type,
        decimal amount,
        DateOnly date) =>
        new(
            messageId,
            Guid.NewGuid(),
            type,
            amount,
            date,
            "Integração RabbitMQ",
            DateTimeOffset.UtcNow);
}
