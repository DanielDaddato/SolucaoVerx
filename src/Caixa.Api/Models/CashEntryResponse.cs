using Caixa.Core.Domain;

namespace Caixa.Api.Models;

/// <summary>Lançamento registrado no caixa.</summary>
public sealed record CashEntryResponse(
    Guid Id,
    CashEntryType Type,
    decimal Amount,
    DateOnly EntryDate,
    string Description,
    DateTimeOffset CreatedAt);