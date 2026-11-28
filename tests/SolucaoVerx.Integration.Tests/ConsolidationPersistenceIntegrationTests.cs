using Caixa.Core.Contracts;
using Caixa.Core.Domain;
using consolidado.Worker.Repositories;
using Consolidado.Api.Repositories;

namespace SolucaoVerx.Integration.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class ConsolidationPersistenceIntegrationTests(IntegrationTestFixture fixture)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GivenMessagesAppliedToPostgres_WhenReportIsQueried_ThenTotalsArePersistedAndDuplicatesIgnored()
    {
        await using var dataSource = await fixture.CreateConsolidationDataSourceAsync();
        var consolidationRepository = new NpgsqlDailyConsolidationRepository(dataSource);
        var reportRepository = new NpgsqlDailyReportRepository(dataSource);
        var date = new DateOnly(2026, 11, 28);
        var credit = CreateMessage(Guid.NewGuid(), CashEntryType.Credit, 125.50m, date);
        var debit = CreateMessage(Guid.NewGuid(), CashEntryType.Debit, 25.25m, date);

        Assert.True(await consolidationRepository.ApplyAsync(credit, CancellationToken.None));
        Assert.False(await consolidationRepository.ApplyAsync(credit, CancellationToken.None));
        Assert.True(await consolidationRepository.ApplyAsync(debit, CancellationToken.None));

        var report = await reportRepository.GetByDateAsync(date, CancellationToken.None);
        var range = await reportRepository.GetRangeAsync(
            date.AddDays(-1),
            date.AddDays(1),
            CancellationToken.None);

        Assert.NotNull(report);
        Assert.Equal(125.50m, report.Credits);
        Assert.Equal(25.25m, report.Debits);
        Assert.Equal(100.25m, report.Balance);
        Assert.Equal(2L, report.EntryCount);
        Assert.Collection(range, item => Assert.Equal(date, item.Date));
    }

    private static CashEntryCreated CreateMessage(
        Guid messageId,
        CashEntryType type,
        decimal amount,
        DateOnly date) =>
        new(
            messageId,
            Guid.NewGuid(),
            type,
            amount,
            date,
            "Integração",
            DateTimeOffset.UtcNow);
}
