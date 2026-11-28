using Caixa.Infrastructure;
using consolidado.Worker;
using consolidado.Worker.Repositories;
using consolidado.Worker.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    options.UseUtcTimestamp = true;
});

var connectionString = builder.Configuration["ConnectionStrings:Cashflow"]
	?? "Host=localhost;Port=5433;Database=consolidado;Username=verx;Password=verx_dev_password";
var dataSource = NpgsqlDataSource.Create(connectionString);

builder.Services.AddSingleton(dataSource);
builder.Services.AddSingleton<IDailyConsolidationRepository, NpgsqlDailyConsolidationRepository>();
builder.Services.AddSingleton<IDailyConsolidationService, DailyConsolidationService>();
builder.Services.AddHostedService<DailyConsolidationConsumer>();

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("Inicializando esquema do banco Consolidado.");
await CashflowDatabase.InitializeConsolidadoAsync(dataSource);
logger.LogInformation("Esquema do banco Consolidado inicializado.");
await host.RunAsync();