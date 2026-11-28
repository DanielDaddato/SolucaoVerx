using Caixa.Core.Domain;
using Xunit;

namespace Caixa.Core.Tests;

public sealed class DailyConsolidationTests
{
    // Dado: uma consolidação diária vazia.
    // Quando: é adicionado um crédito.
    // Então: o total de créditos, o saldo e a quantidade de lançamentos aumentam.
    [Fact]
    public void GivenEmptyConsolidation_WhenCreditAdded_ThenCreditTotalBalanceAndCountIncrease()
    {
        var date = new DateOnly(2026, 11, 26);

        // Quando
        var result = DailyConsolidation.Empty(date).Add(CashEntryType.Credit, 125.50m);

        // Então
        Assert.Equal(125.50m, result.CreditTotal);
        Assert.Equal(0m, result.DebitTotal);
        Assert.Equal(125.50m, result.Balance);
        Assert.Equal(1, result.EntryCount);
    }

    // Dado: uma consolidação diária com crédito.
    // Quando: é adicionado um débito.
    // Então: o total de débitos é positivo e o saldo é créditos menos débitos.
    [Fact]
    public void GivenCreditExists_WhenDebitAdded_ThenDebitTotalIsPositiveAndBalanceDecreases()
    {
        var date = new DateOnly(2026, 11, 26);

        // Quando
        var result = DailyConsolidation.Empty(date)
            .Add(CashEntryType.Credit, 100m)
            .Add(CashEntryType.Debit, 35.25m);

        // Então
        Assert.Equal(100m, result.CreditTotal);
        Assert.Equal(35.25m, result.DebitTotal);
        Assert.Equal(64.75m, result.Balance);
        Assert.Equal(2, result.EntryCount);
    }

    // Dado: um valor zero ou negativo.
    // Quando: ele é adicionado à consolidação como lançamento.
    // Então: a regra de valor positivo rejeita a operação.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GivenNonPositiveAmount_WhenAdded_ThenThrows(decimal amount)
    {
        var consolidation = DailyConsolidation.Empty(new DateOnly(2026, 11, 26));

        // Quando / Então
        Assert.Throws<ArgumentOutOfRangeException>(() => consolidation.Add(CashEntryType.Credit, amount));
    }

    // Dado: um lançamento com mais de duas casas decimais.
    // Quando: o domínio cria o lançamento.
    // Então: a precisão monetária inválida é rejeitada.
    [Fact]
    public void GivenAmountHasMoreThanTwoDecimalPlaces_WhenEntryCreated_ThenThrows()
    {
        // Quando / Então
        Assert.Throws<ArgumentOutOfRangeException>(() => CashEntry.Create(
            CashEntryType.Credit,
            1.001m,
            new DateOnly(2026, 11, 26),
            "Venda",
            DateTimeOffset.UtcNow));
    }

    // Dado: uma descrição com espaços externos.
    // Quando: o domínio cria o lançamento.
    // Então: gera um GUID e armazena a descrição sem espaços externos.
    [Fact]
    public void GivenTextFieldsHaveOuterWhitespace_WhenEntryCreated_ThenFieldsAreTrimmed()
    {
        // Quando
        var entry = CashEntry.Create(
            CashEntryType.Credit,
            10m,
            new DateOnly(2026, 11, 26),
            " Venda ",
            DateTimeOffset.UtcNow);

        // Então
        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal("Venda", entry.Description);
    }

}