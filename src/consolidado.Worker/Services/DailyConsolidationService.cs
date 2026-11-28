using System.Text.Json;
using Caixa.Core.Contracts;
using Caixa.Core.Domain;
using consolidado.Worker.Repositories;
using Microsoft.Extensions.Logging;

namespace consolidado.Worker.Services;

public sealed class DailyConsolidationService(
    IDailyConsolidationRepository repository,
    ILogger<DailyConsolidationService> logger) : IDailyConsolidationService
{
    public async Task<bool> ApplyAsync(
        CashEntryCreated message,
        CancellationToken cancellationToken)
    {
        if (message.MessageId == Guid.Empty
            || message.EntryDate == default
            || message.Amount <= 0
            || decimal.Round(message.Amount, 2) != message.Amount
            || !Enum.IsDefined(message.Type))
            throw new JsonException("O evento contém campos inválidos.");

        var applied = await repository.ApplyAsync(message, cancellationToken);
        if (applied)
            logger.LogInformation("Evento {MessageId} aplicado ao consolidado de {EntryDate}.", message.MessageId, message.EntryDate);
        else
            logger.LogInformation("Evento duplicado {MessageId} ignorado.", message.MessageId);

        return applied;
    }
}
