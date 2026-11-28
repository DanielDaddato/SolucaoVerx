using System.Text.Json.Serialization;
using Caixa.Api.Repositories;
using Caixa.Api.Services;
using Caixa.Infrastructure;
using Microsoft.AspNetCore.HttpLogging;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    options.UseUtcTimestamp = true;
});

var connectionString = builder.Configuration.GetConnectionString("Cashflow")
    ?? "Host=localhost;Port=5432;Database=caixa;Username=verx;Password=verx_dev_password";
var dataSource = NpgsqlDataSource.Create(connectionString);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Caixa API",
        Version = "v1",
        Description = "API para registro e consulta de lançamentos de caixa."
    });
});
builder.Services.AddProblemDetails();
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields =
        HttpLoggingFields.RequestMethod
        | HttpLoggingFields.ResponseStatusCode
        | HttpLoggingFields.Duration;
});
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(dataSource);
builder.Services.AddSingleton<ICashEntryRepository, NpgsqlCashEntryRepository>();
builder.Services.AddScoped<ICashEntryService, CashEntryService>();
builder.Services.AddHostedService<OutboxPublisher>();

var app = builder.Build();
app.Logger.LogInformation("Inicializando esquema do banco de Caixa.");
await CashflowDatabase.InitializeCaixaAsync(dataSource, app.Lifetime.ApplicationStopping);
app.Logger.LogInformation("Esquema do banco de Caixa inicializado.");

app.UseExceptionHandler();
app.UseHttpLogging();
app.UseStatusCodePages();
app.MapOpenApi();
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Caixa API v1");
    options.RoutePrefix = "swagger";
});
app.MapGet("/health/live", () => TypedResults.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (NpgsqlDataSource database, CancellationToken cancellationToken) =>
{
    await using var connection = await database.OpenConnectionAsync(cancellationToken);
    await using var command = new NpgsqlCommand("SELECT 1", connection);
    await command.ExecuteScalarAsync(cancellationToken);
    return TypedResults.Ok(new { status = "ready" });
});
app.MapControllers();

app.Run();