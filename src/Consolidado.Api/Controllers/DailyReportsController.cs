using Consolidado.Api.Models;
using Consolidado.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Consolidado.Api.Controllers;

[ApiController]
[Route("api/reports/daily")]
[Tags("Daily reports")]
public sealed class DailyReportsController(IDailyReportService service) : ControllerBase
{
    [HttpGet("{date}")]
    [ProducesResponseType<DailyReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByDate(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var report = await service.GetByDateAsync(date, cancellationToken);
        return report is null ? NotFound() : Ok(report);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DailyReportResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetRange(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        CancellationToken cancellationToken)
    {
        try
        {
            var reports = await service.GetRangeAsync(from, to, cancellationToken);
            return Ok(reports);
        }
        catch (ArgumentException exception)
        {
            ModelState.AddModelError(exception.ParamName ?? "request", exception.Message);
            return BadRequest(new ValidationProblemDetails(ModelState)
            {
                Status = StatusCodes.Status400BadRequest
            });
        }
    }
}
