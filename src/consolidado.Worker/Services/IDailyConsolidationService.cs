using Caixa.Core.Contracts;

namespace consolidado.Worker.Services;

public interface IDailyConsolidationService
{
    Task<bool> ApplyAsync(CashEntryCreated message, CancellationToken cancellationToken);
}
