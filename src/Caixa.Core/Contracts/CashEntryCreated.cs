using Caixa.Core.Domain;

namespace Caixa.Core.Contracts;

public sealed record CashEntryCreated(
    Guid MessageId,
    Guid EntryId,
    CashEntryType Type,
    decimal Amount,
    DateOnly EntryDate,
    string Description,
    DateTimeOffset CreatedAt);