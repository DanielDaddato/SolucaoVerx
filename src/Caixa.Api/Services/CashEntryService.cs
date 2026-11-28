using Caixa.Api.Models;
using Caixa.Api.Repositories;
using Caixa.Core.Domain;

namespace Caixa.Api.Services;

public sealed class CashEntryService(
    ICashEntryRepository repository,
    ILogger<CashEntryService> logger) : ICashEntryService
{
    public async Task<CashEntryResponse> RegisterNewAsync(
        CashEntryType type,
        decimal amount,
        DateOnly entryDate,
        string description,
        CancellationToken cancellationToken)
    {
        CashEntry entry;
        try
        {
            entry = CashEntry.Create(type, amount, entryDate, description, DateTimeOffset.UtcNow);
        }
        catch (ArgumentException exception)
        {
            LogValidationFailure(exception);
            throw;
        }

        var result = await repository.RegisterAsync(entry, cancellationToken);
        logger.LogInformation(
            "Novo lançamento registrado. Lançamento {EntryId}, data {EntryDate}, tipo {EntryType}.",
            result.Id,
            entry.EntryDate,
            entry.Type);

        return result;
    }

    private void LogValidationFailure(ArgumentException exception) =>
        logger.LogWarning(
            "Lançamento rejeitado pela validação de domínio. Campo {FieldName}.",
            exception.ParamName);

    public async Task<CashEntryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken);

    public async Task<IReadOnlyList<CashEntryResponse>> GetByDateAsync(
        DateOnly date,
        CancellationToken cancellationToken) =>
        await repository.GetByDateAsync(date, cancellationToken);
}