using Consolidado.Api.Models;

namespace Consolidado.Api.Services;

public interface IDailyReportService
{
    Task<DailyReportResponse?> GetByDateAsync(DateOnly date, CancellationToken cancellationToken);

    Task<IReadOnlyList<DailyReportResponse>> GetRangeAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}