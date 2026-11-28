using Caixa.Api.Models;
using Caixa.Core.Domain;

namespace Caixa.Api.Repositories;

public interface ICashEntryRepository
{
    Task<CashEntryResponse> RegisterAsync(CashEntry entry, CancellationToken cancellationToken);

    Task<CashEntryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CashEntryResponse>> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken);
}
