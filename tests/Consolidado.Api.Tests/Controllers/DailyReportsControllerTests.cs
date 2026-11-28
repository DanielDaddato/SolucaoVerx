using Consolidado.Api.Controllers;
using Consolidado.Api.Models;
using Consolidado.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Consolidado.Api.Tests.Controllers;

public sealed class DailyReportsControllerTests
{
    // Dado: não existe relatório consolidado para a data consultada.
    // Quando: o cliente solicita o relatório.
    // Então: a API responde 404 Not Found.
    [Fact]
    public async Task GivenNoReportForDate_WhenQueried_ThenReturnsNotFound()
    {
        var controller = CreateController(new FakeDailyReportService());

        // Quando
        var result = await controller.GetByDate(new DateOnly(2026, 11, 28), CancellationToken.None);

        // Então
        Assert.IsType<NotFoundResult>(result);
    }

    // Dado: existe relatório consolidado para a data consultada.
    // Quando: o cliente solicita o relatório.
    // Então: a API responde 200 com o relatório encontrado.
    [Fact]
    public async Task GivenReportExists_WhenQueried_ThenReturnsReport()
    {
        var report = CreateReport();
        var controller = CreateController(new FakeDailyReportService { Report = report });

        // Quando
        var result = await controller.GetByDate(report.Date, CancellationToken.None);

        // Então
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(report, ok.Value);
    }

    // Dado: existem relatórios dentro do intervalo solicitado.
    // Quando: o cliente solicita os relatórios do intervalo.
    // Então: a API responde 200 com a lista e encaminha o intervalo ao serviço.
    [Fact]
    public async Task GivenReportsExist_WhenRangeRequested_ThenReturnsReportsAndPassesRange()
    {
        var from = new DateOnly(2026, 11, 1);
        var to = new DateOnly(2026, 12, 1);
        var reports = new[] { CreateReport() };
        var service = new FakeDailyReportService { RangeReports = reports };
        var controller = CreateController(service);

        // Quando
        var result = await controller.GetRange(from, to, CancellationToken.None);

        // Então
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(reports, ok.Value);
        Assert.Equal(from, service.RequestedFrom);
        Assert.Equal(to, service.RequestedTo);
    }

    // Dado: um intervalo de datas invertido ou com mais de 31 dias inclusivos.
    // Quando: o cliente solicita os relatórios do intervalo.
    // Então: a API responde 400 e identifica o campo inválido.
    [Theory]
    [InlineData(2026, 11, 29, 2026, 11, 28, "from")]
    [InlineData(2026, 11, 1, 2026, 12, 3, "to")]
    public async Task GivenInvalidRange_WhenRequested_ThenReturnsBadRequestForInvalidField(
        int fromYear,
        int fromMonth,
        int fromDay,
        int toYear,
        int toMonth,
        int toDay,
        string field)
    {
        var controller = CreateController(new FakeDailyReportService
        {
            RangeException = new ArgumentException("Período inválido.", field)
        });

        // Quando
        var result = await controller.GetRange(
            new DateOnly(fromYear, fromMonth, fromDay),
            new DateOnly(toYear, toMonth, toDay),
            CancellationToken.None);

        // Então
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var validation = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Contains(field, validation.Errors.Keys);
    }

    private static DailyReportsController CreateController(IDailyReportService service) =>
        new(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    private static DailyReportResponse CreateReport() => new(
        new DateOnly(2026, 11, 28),
        125.50m,
        0m,
        125.50m,
        1,
        DateTimeOffset.UtcNow);

    private sealed class FakeDailyReportService : IDailyReportService
    {
        public DailyReportResponse? Report { get; init; }

        public ArgumentException? RangeException { get; init; }

        public IReadOnlyList<DailyReportResponse> RangeReports { get; init; } = [];

        public DateOnly? RequestedFrom { get; private set; }

        public DateOnly? RequestedTo { get; private set; }

        public Task<DailyReportResponse?> GetByDateAsync(DateOnly date, CancellationToken cancellationToken) =>
            Task.FromResult(Report);

        public Task<IReadOnlyList<DailyReportResponse>> GetRangeAsync(
            DateOnly from,
            DateOnly to,
            CancellationToken cancellationToken) =>
            GetRangeCoreAsync(from, to);

        private Task<IReadOnlyList<DailyReportResponse>> GetRangeCoreAsync(DateOnly from, DateOnly to)
        {
            RequestedFrom = from;
            RequestedTo = to;

            return RangeException is not null
                ? Task.FromException<IReadOnlyList<DailyReportResponse>>(RangeException)
                : Task.FromResult(RangeReports);
        }
    }
}
