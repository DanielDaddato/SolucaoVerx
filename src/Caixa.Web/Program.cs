using Caixa.Web.Components;
using Caixa.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    options.UseUtcTimestamp = true;
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient("CashApi", client =>
    client.BaseAddress = new Uri(
        builder.Configuration["ApiUrls:Cash"] ?? "http://localhost:8080/"));
builder.Services.AddHttpClient("ReportsApi", client =>
    client.BaseAddress = new Uri(
        builder.Configuration["ApiUrls:Reports"] ?? "http://localhost:8081/"));
builder.Services.AddScoped<CashflowApiClient>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
