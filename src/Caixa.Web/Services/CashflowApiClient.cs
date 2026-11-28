using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Caixa.Web.Models;

namespace Caixa.Web.Services;

public sealed class CashflowApiClient(IHttpClientFactory httpClientFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<CashEntryResponse> CreateEntryAsync(
        CreateCashEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClientFactory
            .CreateClient("CashApi")
            .PostAsJsonAsync("api/entries", request, JsonOptions, cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadRequiredAsync<CashEntryResponse>(response, cancellationToken);
    }

    public async Task<IReadOnlyList<CashEntryResponse>> GetEntriesByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClientFactory
            .CreateClient("CashApi")
            .GetAsync($"api/entries?date={date:yyyy-MM-dd}", cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadRequiredAsync<List<CashEntryResponse>>(response, cancellationToken);
    }

    public async Task<IReadOnlyList<DailyReportResponse>> GetReportsAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClientFactory
            .CreateClient("ReportsApi")
            .GetAsync($"api/reports/daily?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}", cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadRequiredAsync<List<DailyReportResponse>>(response, cancellationToken);
    }

    private static async Task<T> ReadRequiredAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
        where T : class =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
        ?? throw new InvalidOperationException("A API retornou uma resposta vazia ou inválida.");

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var problem = await response.Content.ReadFromJsonAsync<ApiProblem>(JsonOptions, cancellationToken);
        var details = new List<string>();
        if (!string.IsNullOrWhiteSpace(problem?.Detail))
            details.Add(problem.Detail);

        if (problem?.Errors is not null)
            details.AddRange(problem.Errors.SelectMany(error => error.Value));

        var message = details.Count > 0
            ? string.Join(" ", details)
            : problem?.Title ?? $"A API respondeu com {(int)response.StatusCode} ({response.StatusCode}).";

        throw new HttpRequestException(message, null, response.StatusCode);
    }

    private sealed record ApiProblem
    {
        public string? Title { get; init; }

        public string? Detail { get; init; }

        public Dictionary<string, string[]>? Errors { get; init; }
    }
}
