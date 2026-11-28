using Caixa.Api.Models;
using Caixa.Core.Domain;

namespace Caixa.Api.Services;

public interface ICashEntryService
{
    Task<CashEntryResponse> RegisterNewAsync(
        CashEntryType type,
        decimal amount,
        DateOnly entryDate,
        string description,
        CancellationToken cancellationToken);

    Task<CashEntryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CashEntryResponse>> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken);
}