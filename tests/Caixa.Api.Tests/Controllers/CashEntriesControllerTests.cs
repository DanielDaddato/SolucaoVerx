using Caixa.Api.Controllers;
using Caixa.Api.Models;
using Caixa.Api.Services;
using Caixa.Core.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Caixa.Api.Tests.Controllers;

public sealed class CashEntriesControllerTests
{
    // Dado: uma nova transação do POS.
    // Quando: a API recebe o POST.
    // Então: retorna 201 com a rota de consulta pelo GUID criado.
    [Fact]
    public async Task GivenNewPosEntry_WhenRegistered_ThenReturnsCreatedWithGuidLookupRoute()
    {
        var entry = CreateEntry();
        var controller = CreateController(new FakeCashEntryService
        {
            Entry = entry
        });

        // Quando
        var result = await controller.Register(CreateRequest(), CancellationToken.None);

        // Então
        var created = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(nameof(CashEntriesController.GetById), created.ActionName);
        Assert.Equal(entry.Id, created.RouteValues!["id"]);
    }

    // Dado: uma requisição sem a data obrigatória do lançamento.
    // Quando: a API recebe o POST.
    // Então: responde 400 com os detalhes de validação.
    [Fact]
    public async Task GivenMissingEntryDate_WhenPosted_ThenReturnsValidationProblem()
    {
        var controller = CreateController(new FakeCashEntryService());
        var request = CreateRequest() with { EntryDate = default };

        // Quando
        var result = await controller.Register(request, CancellationToken.None);

        // Então
        var validation = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, validation.StatusCode);
        Assert.IsType<ValidationProblemDetails>(validation.Value);
    }

    // Dado: um GUID sem lançamento correspondente.
    // Quando: o cliente consulta o lançamento.
    // Então: a API responde 404 Not Found.
    [Fact]
    public async Task GivenUnknownId_WhenQueried_ThenReturnsNotFound()
    {
        var controller = CreateController(new FakeCashEntryService());

        // Quando
        var result = await controller.GetById(Guid.NewGuid(), CancellationToken.None);

        // Então
        Assert.IsType<NotFoundResult>(result);
    }

    private static CashEntriesController CreateController(ICashEntryService service) =>
        new(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    private static CreateCashEntryRequest CreateRequest() => new()
    {
        Type = CashEntryType.Credit,
        Amount = 25m,
        EntryDate = new DateOnly(2026, 11, 28),
        Description = "Venda"
    };

    private static CashEntryResponse CreateEntry() => new(
        Guid.NewGuid(),
        CashEntryType.Credit,
        25m,
        new DateOnly(2026, 11, 28),
        "Venda",
        DateTimeOffset.UtcNow);

    private sealed class FakeCashEntryService : ICashEntryService
    {
        public CashEntryResponse Entry { get; init; } = CreateEntry();

        public Task<CashEntryResponse> RegisterNewAsync(
            CashEntryType type,
            decimal amount,
            DateOnly entryDate,
            string description,
            CancellationToken cancellationToken) =>
            Task.FromResult(Entry);

        public Task<CashEntryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<CashEntryResponse?>(null);

        public Task<IReadOnlyList<CashEntryResponse>> GetByDateAsync(
            DateOnly date,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CashEntryResponse>>([]);
    }
}
