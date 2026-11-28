using System.Text.Json;
using Caixa.Core.Contracts;
using Caixa.Core.Domain;
using consolidado.Worker.Repositories;
using consolidado.Worker.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Consolidado.Worker.Tests.Services;

public sealed class DailyConsolidationServiceTests
{
    // Dado: uma mensagem válida e um repositório que a aplica.
    // Quando: o serviço processa a mensagem.
    // Então: a mesma mensagem é encaminhada ao repositório e o resultado é sucesso.
    [Fact]
    public async Task GivenValidMessage_WhenApplied_ThenPassesItToRepository()
    {
        var message = CreateMessage();
        var repository = new FakeDailyConsolidationRepository();
        var service = new DailyConsolidationService(
            repository,
            NullLogger<DailyConsolidationService>.Instance);

        // Quando
        var applied = await service.ApplyAsync(message, CancellationToken.None);

        // Então
        Assert.True(applied);
        Assert.Same(message, repository.AppliedMessage);
    }

    // Dado: uma mensagem que o repositório identifica como já processada.
    // Quando: o serviço tenta aplicá-la novamente.
    // Então: o resultado indica que nenhuma nova consolidação foi feita.
    [Fact]
    public async Task GivenDuplicateMessage_WhenApplied_ThenReturnsFalse()
    {
        var repository = new FakeDailyConsolidationRepository { Result = false };
        var service = new DailyConsolidationService(
            repository,
            NullLogger<DailyConsolidationService>.Instance);

        // Quando
        var applied = await service.ApplyAsync(CreateMessage(), CancellationToken.None);

        // Então
        Assert.False(applied);
    }

    // Dado: uma mensagem com qualquer campo validado em formato inválido.
    // Quando: o serviço tenta processá-la.
    // Então: a mensagem é rejeitada e não é encaminhada ao repositório.
    [Theory]
    [InlineData("message-id")]
    [InlineData("entry-date")]
    [InlineData("zero-amount")]
    [InlineData("negative-amount")]
    [InlineData("fractional-amount")]
    [InlineData("entry-type")]
    public async Task GivenInvalidMessage_WhenApplied_ThenRejectsWithoutCallingRepository(
        string invalidField)
    {
        var repository = new FakeDailyConsolidationRepository();
        var service = new DailyConsolidationService(
            repository,
            NullLogger<DailyConsolidationService>.Instance);
        var invalidMessage = invalidField switch
        {
            "message-id" => CreateMessage() with { MessageId = Guid.Empty },
            "entry-date" => CreateMessage() with { EntryDate = default },
            "zero-amount" => CreateMessage() with { Amount = 0m },
            "negative-amount" => CreateMessage() with { Amount = -1m },
            "fractional-amount" => CreateMessage() with { Amount = 1.001m },
            "entry-type" => CreateMessage() with { Type = (CashEntryType)999 },
            _ => throw new ArgumentOutOfRangeException(nameof(invalidField), invalidField, null)
        };

        // Quando / Então
        await Assert.ThrowsAsync<JsonException>(() =>
            service.ApplyAsync(invalidMessage, CancellationToken.None));

        // Então
        Assert.Null(repository.AppliedMessage);
    }

    private static CashEntryCreated CreateMessage() => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        CashEntryType.Credit,
        125.50m,
        new DateOnly(2026, 11, 28),
        "Venda",
        DateTimeOffset.UtcNow);

    private sealed class FakeDailyConsolidationRepository : IDailyConsolidationRepository
    {
        public CashEntryCreated? AppliedMessage { get; private set; }

        public bool Result { get; init; } = true;

        public Task<bool> ApplyAsync(CashEntryCreated message, CancellationToken cancellationToken)
        {
            AppliedMessage = message;
            return Task.FromResult(Result);
        }
    }
}
