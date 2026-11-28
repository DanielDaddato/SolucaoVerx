using Caixa.Api.Models;
using Caixa.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Caixa.Api.Controllers;

[ApiController]
[Route("api/entries")]
[Tags("Cash entries")]
public sealed class CashEntriesController(ICashEntryService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<CashEntryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(
        [FromBody] CreateCashEntryRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EntryDate == default)
        {
            ModelState.AddModelError("entryDate", "Informe uma data válida para o lançamento.");
            return BadRequest(new ValidationProblemDetails(ModelState)
            {
                Status = StatusCodes.Status400BadRequest
            });
        }

        try
        {
            var entry = await service.RegisterNewAsync(
                request.Type,
                request.Amount,
                request.EntryDate,
                request.Description,
                cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id = entry.Id }, entry);
        }
        catch (ArgumentException exception)
        {
            ModelState.AddModelError("request", exception.Message);
            return BadRequest(new ValidationProblemDetails(ModelState)
            {
                Status = StatusCodes.Status400BadRequest
            });
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CashEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var entry = await service.GetByIdAsync(id, cancellationToken);
        return entry is null ? NotFound() : Ok(entry);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CashEntryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByDate(
        [FromQuery] DateOnly date,
        CancellationToken cancellationToken)
    {
        var entries = await service.GetByDateAsync(date, cancellationToken);
        return Ok(entries);
    }
}
