using Caixa.Core.Contracts;

namespace consolidado.Worker.Repositories;

public interface IDailyConsolidationRepository
{
    Task<bool> ApplyAsync(CashEntryCreated message, CancellationToken cancellationToken);
}
