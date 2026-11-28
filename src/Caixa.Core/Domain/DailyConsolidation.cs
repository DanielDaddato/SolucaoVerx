namespace Caixa.Core.Domain;

public sealed record DailyConsolidation(
    DateOnly EntryDate,
    decimal CreditTotal,
    decimal DebitTotal,
    decimal Balance,
    long EntryCount)
{
    public static DailyConsolidation Empty(DateOnly entryDate) =>
        new(entryDate, 0m, 0m, 0m, 0);

    public DailyConsolidation Add(CashEntryType type, decimal amount)
    {
        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount));

        return type switch
        {
            CashEntryType.Credit => this with
            {
                CreditTotal = CreditTotal + amount,
                Balance = Balance + amount,
                EntryCount = EntryCount + 1
            },
            CashEntryType.Debit => this with
            {
                DebitTotal = DebitTotal + amount,
                Balance = Balance - amount,
                EntryCount = EntryCount + 1
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}