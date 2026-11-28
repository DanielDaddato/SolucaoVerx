using Caixa.Core.Domain;

namespace Caixa.Api.Models;

/// <summary>Dados necessários para registrar um lançamento no caixa.</summary>
public sealed record CreateCashEntryRequest
{
    public required CashEntryType Type { get; init; }

    public required decimal Amount { get; init; }

    public required DateOnly EntryDate { get; init; }

    public required string Description { get; init; }
}