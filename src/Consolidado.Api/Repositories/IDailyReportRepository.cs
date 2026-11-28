using Consolidado.Api.Models;

namespace Consolidado.Api.Repositories;

public interface IDailyReportRepository
{
    Task<DailyReportResponse?> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DailyReportResponse>> GetRangeAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}
