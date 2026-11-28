using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using consolidado.Worker;
using consolidado.Worker.Repositories;
using consolidado.Worker.Services;
using Consolidado.Api.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace SolucaoVerx.Integration.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class CaixaAvailabilityLoadTests(IntegrationTestFixture fixture)
{
    private const int RequestsPerSecond = 50;
    private const int DurationSeconds = 10;
    private const int RequestsPerPhase = RequestsPerSecond * DurationSeconds;
    private const int MinimumSuccessfulRequests = RequestsPerPhase * 95 / 100;
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(60);

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("LoadTest", "true")]
    public async Task GivenConsolidationConsumerIsDown_WhenCaixaReceives50RequestsPerSecond_ThenRequestsAreAcceptedAndLaterConsolidated()
    {
        await using var cashDataSource = await fixture.CreateCashDataSourceAsync();
        await using var consolidationDataSource = await fixture.CreateConsolidationDataSourceAsync();

        var rabbitMqUri = new Uri(fixture.RabbitMq.GetConnectionString());
        var rabbitConnectionFactory = new ConnectionFactory { Uri = rabbitMqUri };

        var baseAddress = GetAvailableBaseAddress();
        var apiConnectionString = new NpgsqlConnectionStringBuilder(cashDataSource.ConnectionString)
        {
            Password = "verx_integration_password"
        };
        await using var apiProcess = StartCaixaApi(baseAddress, apiConnectionString.ConnectionString, rabbitMqUri);
        using var client = new HttpClient
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(30)
        };
        await WaitForReadinessAsync(client, apiProcess);

        var entryDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var outageLoad = await SendLoadAsync(client, entryDate);
        AssertAtLeast95PercentSuccessful(outageLoad, "com o consumidor de consolidação parado");

        Assert.Equal(outageLoad.SuccessfulRequests, await CountAsync(cashDataSource, "SELECT COUNT(*) FROM cash_entries"));
        Assert.Equal(outageLoad.SuccessfulRequests, await CountAsync(cashDataSource, "SELECT COUNT(*) FROM outbox_messages"));
        var outageQueueDepth = await WaitForQueueDepthAsync(
            rabbitConnectionFactory,
            outageLoad.SuccessfulRequests);
        Assert.Equal(outageLoad.SuccessfulRequests, outageQueueDepth);

        var workerBuilder = Host.CreateApplicationBuilder();
        workerBuilder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Cashflow"] = consolidationDataSource.ConnectionString,
            ["RabbitMq:HostName"] = rabbitMqUri.Host,
            ["RabbitMq:Port"] = rabbitMqUri.Port.ToString(),
            ["RabbitMq:UserName"] = "verx",
            ["RabbitMq:Password"] = "verx_integration_password"
        });
        workerBuilder.Logging.ClearProviders();
        workerBuilder.Services.AddSingleton(consolidationDataSource);
        workerBuilder.Services.AddSingleton<IDailyConsolidationRepository, NpgsqlDailyConsolidationRepository>();
        workerBuilder.Services.AddSingleton<IDailyConsolidationService, DailyConsolidationService>();
        workerBuilder.Services.AddHostedService<DailyConsolidationConsumer>();

        using var worker = workerBuilder.Build();
        await worker.StartAsync();

        try
        {
            await WaitForEntryCountAsync(
                consolidationDataSource,
                entryDate,
                outageLoad.SuccessfulRequests);

            var peakLoad = await SendLoadAsync(client, entryDate);
            AssertAtLeast95PercentSuccessful(peakLoad, "com o consumidor de consolidação ativo");

            var totalSuccessfulRequests = outageLoad.SuccessfulRequests + peakLoad.SuccessfulRequests;
            Assert.Equal(totalSuccessfulRequests, await CountAsync(cashDataSource, "SELECT COUNT(*) FROM cash_entries"));
            Assert.Equal(totalSuccessfulRequests, await CountAsync(cashDataSource, "SELECT COUNT(*) FROM outbox_messages"));
            await WaitForEntryCountAsync(consolidationDataSource, entryDate, totalSuccessfulRequests);
            Assert.Equal(
                totalSuccessfulRequests,
                await CountAsync(consolidationDataSource, "SELECT COUNT(*) FROM processed_messages"));
            await WaitForQueueDepthAsync(rabbitConnectionFactory, expectedDepth: 0);
        }
        finally
        {
            await worker.StopAsync();
        }
    }

    private static Uri GetAvailableBaseAddress()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return new Uri($"http://127.0.0.1:{port}");
    }

    private static RunningApi StartCaixaApi(Uri baseAddress, string connectionString, Uri rabbitMqUri)
    {
        var repositoryRoot = FindRepositoryRoot();
        var apiProjectPath = Path.Combine(repositoryRoot, "src", "Caixa.Api", "Caixa.Api.csproj");
        var processStartInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        processStartInfo.ArgumentList.Add("run");
        processStartInfo.ArgumentList.Add("--no-build");
        processStartInfo.ArgumentList.Add("--no-launch-profile");
        processStartInfo.ArgumentList.Add("--project");
        processStartInfo.ArgumentList.Add(apiProjectPath);
        processStartInfo.Environment["ASPNETCORE_URLS"] = baseAddress.ToString();
        processStartInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        processStartInfo.Environment["ConnectionStrings__Cashflow"] = connectionString;
        processStartInfo.Environment["RabbitMq__HostName"] = rabbitMqUri.Host;
        processStartInfo.Environment["RabbitMq__Port"] = rabbitMqUri.Port.ToString();
        processStartInfo.Environment["RabbitMq__UserName"] = "verx";
        processStartInfo.Environment["RabbitMq__Password"] = "verx_integration_password";
        processStartInfo.Environment["Logging__LogLevel__Default"] = "Error";

        var output = new ConcurrentQueue<string>();
        var process = new Process { StartInfo = processStartInfo };
        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is not null)
                output.Enqueue(args.Data);
        };
        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is not null)
                output.Enqueue(args.Data);
        };

        if (!process.Start())
            throw new InvalidOperationException("Não foi possível iniciar a Caixa API para o teste de carga.");

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new RunningApi(process, output);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SolucaoVerx.sln")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Não foi possível localizar a raiz do repositório SolucaoVerx.");
    }

    private static async Task WaitForReadinessAsync(HttpClient client, RunningApi apiProcess)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < WaitTimeout)
        {
            if (apiProcess.Process.HasExited)
                throw new InvalidOperationException(
                    $"A Caixa API encerrou antes de ficar pronta. Saída: {apiProcess.GetOutput()}");

            try
            {
                using var response = await client.GetAsync("/health/ready");
                if (response.StatusCode == HttpStatusCode.OK)
                    return;
            }
            catch (HttpRequestException)
            {
                // Kestrel may not be listening yet while the process initializes.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        throw new TimeoutException($"A Caixa API não ficou pronta. Saída: {apiProcess.GetOutput()}");
    }

    private static async Task<LoadResult> SendLoadAsync(HttpClient client, DateOnly entryDate)
    {
        var failures = new ConcurrentQueue<string>();
        var successfulRequests = 0;
        var stopwatch = Stopwatch.StartNew();
        var requests = Enumerable.Range(0, RequestsPerPhase)
            .Select(SendScheduledRequestAsync)
            .ToArray();

        await Task.WhenAll(requests);

        return new LoadResult(
            RequestsPerPhase,
            successfulRequests,
            failures.ToArray(),
            stopwatch.Elapsed);

        async Task SendScheduledRequestAsync(int index)
        {
            var scheduledStart = TimeSpan.FromMilliseconds(index * 1000d / RequestsPerSecond);
            var delay = scheduledStart - stopwatch.Elapsed;
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay);

            try
            {
                using var response = await client.PostAsJsonAsync(
                    "/api/entries",
                    new
                    {
                        type = "Credit",
                        amount = 1m,
                        entryDate,
                        description = $"Carga {index}"
                    });

                if (response.StatusCode == HttpStatusCode.Created)
                {
                    Interlocked.Increment(ref successfulRequests);
                    return;
                }

                var responseBody = await response.Content.ReadAsStringAsync();
                failures.Enqueue($"{(int)response.StatusCode}: {responseBody}");
            }
            catch (HttpRequestException exception)
            {
                failures.Enqueue(exception.Message);
            }
            catch (TaskCanceledException exception)
            {
                failures.Enqueue(exception.Message);
            }
        }
    }

    private static void AssertAtLeast95PercentSuccessful(LoadResult result, string scenario)
    {
        Assert.True(
            result.SuccessfulRequests >= MinimumSuccessfulRequests,
            $"A carga {scenario} aceitou {result.SuccessfulRequests}/{result.RequestedRequests} requisições " +
            $"({result.LostPercentage:P2} de perda) em {result.Elapsed.TotalSeconds:F2}s. " +
            $"Falhas: {string.Join(" | ", result.FailureSamples.Take(5))}");
    }

    private static async Task<long> CountAsync(NpgsqlDataSource dataSource, string sql)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<long> WaitForQueueDepthAsync(
        ConnectionFactory connectionFactory,
        long expectedDepth)
    {
        using var connection = connectionFactory.CreateConnection();
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < WaitTimeout)
        {
            using var channel = connection.CreateModel();
            try
            {
                var queue = channel.QueueDeclarePassive("daily-consolidation.entries");
                if (queue.MessageCount == expectedDepth)
                    return queue.MessageCount;
            }
            catch (OperationInterruptedException exception) when (exception.ShutdownReason?.ReplyCode == 404)
            {
                // The outbox publisher has not declared the queue yet.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        throw new TimeoutException($"A fila não atingiu a profundidade esperada de {expectedDepth} mensagens.");
    }

    private static async Task WaitForEntryCountAsync(
        NpgsqlDataSource dataSource,
        DateOnly entryDate,
        long expectedCount)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < WaitTimeout)
        {
            await using var connection = await dataSource.OpenConnectionAsync();
            await using var command = new NpgsqlCommand(
                "SELECT entry_count FROM daily_consolidations WHERE entry_date = @entryDate",
                connection);
            command.Parameters.AddWithValue("entryDate", entryDate);
            var result = await command.ExecuteScalarAsync();
            if (result is not null && Convert.ToInt64(result) == expectedCount)
                return;

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        throw new TimeoutException($"O consolidado não atingiu {expectedCount} lançamentos para {entryDate}.");
    }

    private sealed record LoadResult(
        int RequestedRequests,
        int SuccessfulRequests,
        string[] FailureSamples,
        TimeSpan Elapsed)
    {
        public double LostPercentage => 1d - (double)SuccessfulRequests / RequestedRequests;
    }

    private sealed class RunningApi : IAsyncDisposable
    {
        private readonly Process process;
        private readonly ConcurrentQueue<string> output;

        public RunningApi(Process process, ConcurrentQueue<string> output)
        {
            this.process = process;
            this.output = output;
        }

        public Process Process => process;

        public string GetOutput() => string.Join(Environment.NewLine, output);

        public async ValueTask DisposeAsync()
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            process.Dispose();
        }
    }
}
