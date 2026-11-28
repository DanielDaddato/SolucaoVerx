using Consolidado.Api.Models;
using Consolidado.Api.Repositories;

namespace Consolidado.Api.Services;

public sealed class DailyReportService(
    IDailyReportRepository repository,
    ILogger<DailyReportService> logger) : IDailyReportService
{
    public async Task<DailyReportResponse?> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var report = await repository.GetByDateAsync(date, cancellationToken);
        if (report is null)
            logger.LogDebug("Relatório diário ainda não disponível para {ReportDate}.", date);
        else
            logger.LogInformation("Relatório diário consultado para {ReportDate}.", date);

        return report;
    }

    public async Task<IReadOnlyList<DailyReportResponse>> GetRangeAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        if (from > to)
        {
            logger.LogWarning("Consulta de relatórios rejeitada: data inicial após data final.");
            throw new ArgumentException("A data inicial deve ser menor ou igual a data final.", nameof(from));
        }

        if (to.DayNumber - from.DayNumber > 30)
        {
            logger.LogWarning(
                "Consulta de relatórios rejeitada: intervalo maior que 31 dias. Data inicial {FromDate}, data final {ToDate}.",
                from,
                to);
            throw new ArgumentException("O período máximo permitido é de 31 dias.", nameof(to));
        }

        var reports = await repository.GetRangeAsync(from, to, cancellationToken);
        logger.LogInformation(
            "Consulta de relatórios concluída para o período {FromDate} a {ToDate}; dias retornados {ReportCount}.",
            from,
            to,
            reports.Count);

        return reports;
    }
}