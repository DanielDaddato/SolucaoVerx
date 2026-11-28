using Consolidado.Api.Models;
using Consolidado.Api.Repositories;
using Consolidado.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Consolidado.Api.Tests.Services;

public sealed class DailyReportServiceTests
{
    // Dado: um intervalo de 31 dias inclusivos.
    // Quando: o serviço consulta o relatório.
    // Então: aceita o intervalo e o repassa ao repositório sem alterações.
    [Fact]
    public async Task Given31DayRange_WhenRequested_ThenPassesRangeToRepository()
    {
        var repository = new FakeDailyReportRepository();
        var service = new DailyReportService(repository, NullLogger<DailyReportService>.Instance);
        var from = new DateOnly(2026, 11, 1);
        var to = new DateOnly(2026, 12, 1);

        // Quando
        await service.GetRangeAsync(from, to, CancellationToken.None);

        // Então
        Assert.Equal(from, repository.RequestedFrom);
        Assert.Equal(to, repository.RequestedTo);
    }

    // Dado: uma data inicial posterior à data final.
    // Quando: o serviço consulta o relatório.
    // Então: rejeita o intervalo e não chama o repositório.
    [Fact]
    public async Task GivenStartAfterEnd_WhenRangeRequested_ThenRejectsWithoutCallingRepository()
    {
        var repository = new FakeDailyReportRepository();
        var service = new DailyReportService(repository, NullLogger<DailyReportService>.Instance);

        // Quando / Então
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetRangeAsync(
                new DateOnly(2026, 11, 2),
                new DateOnly(2026, 11, 1),
                CancellationToken.None));

        Assert.Equal("from", exception.ParamName);
        Assert.Null(repository.RequestedFrom);
    }

    // Dado: um intervalo superior a 31 dias inclusivos.
    // Quando: o serviço consulta o relatório.
    // Então: rejeita o intervalo e não chama o repositório.
    [Fact]
    public async Task GivenRangeOver31Days_WhenRequested_ThenRejectsWithoutCallingRepository()
    {
        var repository = new FakeDailyReportRepository();
        var service = new DailyReportService(repository, NullLogger<DailyReportService>.Instance);

        // Quando / Então
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetRangeAsync(
                new DateOnly(2026, 11, 1),
                new DateOnly(2026, 12, 2),
                CancellationToken.None));

        Assert.Equal("to", exception.ParamName);
        Assert.Null(repository.RequestedFrom);
    }

    private sealed class FakeDailyReportRepository : IDailyReportRepository
    {
        public DateOnly? RequestedFrom { get; private set; }

        public DateOnly? RequestedTo { get; private set; }

        public Task<DailyReportResponse?> GetByDateAsync(
            DateOnly date,
            CancellationToken cancellationToken) =>
            Task.FromResult<DailyReportResponse?>(null);

        public Task<IReadOnlyList<DailyReportResponse>> GetRangeAsync(
            DateOnly from,
            DateOnly to,
            CancellationToken cancellationToken)
        {
            RequestedFrom = from;
            RequestedTo = to;
            return Task.FromResult<IReadOnlyList<DailyReportResponse>>([]);
        }
    }
}
