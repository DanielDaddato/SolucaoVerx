using Consolidado.Api.Services;
using Consolidado.Api.Repositories;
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
    ?? "Host=localhost;Port=5433;Database=consolidado;Username=verx;Password=verx_dev_password";
var dataSource = NpgsqlDataSource.Create(connectionString);

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Consolidado API",
        Version = "v1",
        Description = "API para consulta dos consolidados diários de caixa."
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
builder.Services.AddControllers();
builder.Services.AddSingleton(dataSource);
builder.Services.AddSingleton<IDailyReportRepository, NpgsqlDailyReportRepository>();
builder.Services.AddScoped<IDailyReportService, DailyReportService>();

var app = builder.Build();
app.Logger.LogInformation("Inicializando esquema do banco Consolidado.");
await CashflowDatabase.InitializeConsolidadoAsync(dataSource, app.Lifetime.ApplicationStopping);
app.Logger.LogInformation("Esquema do banco Consolidado inicializado.");

app.UseExceptionHandler();
app.UseHttpLogging();
app.UseStatusCodePages();
app.MapOpenApi();
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Consolidado API v1");
    options.RoutePrefix = "swagger";
});
app.MapGet("/health/live", () => TypedResults.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (NpgsqlDataSource dataSource, CancellationToken cancellationToken) =>
{
    await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
    await using var command = new NpgsqlCommand("SELECT 1", connection);
    await command.ExecuteScalarAsync(cancellationToken);
    return TypedResults.Ok(new { status = "ready" });
});
app.MapControllers();

app.Run();