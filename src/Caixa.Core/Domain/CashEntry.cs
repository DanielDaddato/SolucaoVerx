namespace Caixa.Core.Domain;

public sealed record CashEntry(
    Guid Id,
    CashEntryType Type,
    decimal Amount,
    DateOnly EntryDate,
    string Description,
    DateTimeOffset CreatedAt)
{
    public static CashEntry Create(
        CashEntryType type,
        decimal amount,
        DateOnly entryDate,
        string description,
        DateTimeOffset createdAt)
    {
        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));

        if (amount <= 0 || amount > 9_999_999_999_999_999.99m)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor deve ser positivo e caber no limite monetário suportado.");

        if (decimal.Round(amount, 2) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor deve ter no máximo duas casas decimais.");

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 250)
            throw new ArgumentException("A descrição deve ter entre 1 e 250 caracteres.", nameof(description));

        return new CashEntry(
            Guid.NewGuid(),
            type,
            amount,
            entryDate,
            description.Trim(),
            createdAt);
    }
}