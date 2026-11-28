namespace Consolidado.Api.Models;

/// <summary>Resumo financeiro consolidado de um dia de operação.</summary>
public sealed record DailyReportResponse(
    DateOnly Date,
    decimal Credits,
    decimal Debits,
    decimal Balance,
    long EntryCount,
    DateTimeOffset UpdatedAt);