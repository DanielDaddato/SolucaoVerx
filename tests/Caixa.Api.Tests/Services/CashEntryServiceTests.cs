using Caixa.Api.Models;
using Caixa.Api.Repositories;
using Caixa.Api.Services;
using Caixa.Core.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Caixa.Api.Tests.Services;

public sealed class CashEntryServiceTests
{
    // Dado: dados válidos de uma transação originada no POS.
    // Quando: o serviço registra a transação.
    // Então: gera o GUID único do lançamento e normaliza sua descrição.
    [Fact]
    public async Task GivenValidPosEntry_WhenRegistered_ThenGeneratesGuidAndNormalizesDescription()
    {
        var repository = new FakeCashEntryRepository();
        var service = new CashEntryService(repository, NullLogger<CashEntryService>.Instance);

        // Quando
        var response = await service.RegisterNewAsync(
            CashEntryType.Credit,
            125.50m,
            new DateOnly(2026, 11, 28),
            " Venda balcão ",
            CancellationToken.None);

        // Então
        Assert.NotNull(repository.RegisteredEntry);
        Assert.NotEqual(Guid.Empty, repository.RegisteredEntry.Id);
        Assert.Equal(repository.RegisteredEntry.Id, response.Id);
        Assert.Equal("Venda balcão", repository.RegisteredEntry.Description);
        Assert.Equal(125.50m, repository.RegisteredEntry.Amount);
    }

    // Dado: um lançamento com valor não positivo.
    // Quando: o serviço tenta registrar o lançamento.
    // Então: a validação rejeita a operação antes de chamar o repositório.
    [Fact]
    public async Task GivenNonPositiveAmount_WhenRegistered_ThenThrowsBeforeRepositoryCall()
    {
        var repository = new FakeCashEntryRepository();
        var service = new CashEntryService(repository, NullLogger<CashEntryService>.Instance);

        // Quando / Então
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.RegisterNewAsync(
                CashEntryType.Credit,
                0m,
                new DateOnly(2026, 11, 28),
                "Venda",
                CancellationToken.None));

        Assert.Null(repository.RegisteredEntry);
    }

    private sealed class FakeCashEntryRepository : ICashEntryRepository
    {
        public CashEntry? RegisteredEntry { get; private set; }

        public Task<CashEntryResponse> RegisterAsync(
            CashEntry entry,
            CancellationToken cancellationToken)
        {
            RegisteredEntry = entry;
            return Task.FromResult(new CashEntryResponse(
                entry.Id,
                entry.Type,
                entry.Amount,
                entry.EntryDate,
                entry.Description,
                entry.CreatedAt));
        }

        public Task<CashEntryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<CashEntryResponse?>(null);

        public Task<IReadOnlyList<CashEntryResponse>> GetByDateAsync(
            DateOnly date,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CashEntryResponse>>([]);
    }
}
