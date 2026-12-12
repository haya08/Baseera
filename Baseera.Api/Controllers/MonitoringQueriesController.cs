using Baseera.Core.MonitoringQueries.Abstracts;
using Microsoft.AspNetCore.Mvc;

namespace Baseera.Api.Controllers;


[ApiController]
[Route("api/[controller]")]
public class MonitoringQueriesController : ControllerBase
{
    private readonly IMonitoringQueryService _monitoringQueryService;

    public MonitoringQueriesController(
        IMonitoringQueryService monitoringQueryService)
    {
        _monitoringQueryService = monitoringQueryService;
    }

    [HttpPost("generate/{brandId:guid}")]
    public async Task<IActionResult> Generate(
        Guid brandId,
        CancellationToken cancellationToken)
    {
        var queries = await _monitoringQueryService.GenerateAndSaveAsync(
            brandId,
            cancellationToken);

        return Ok(queries);
    }

    [HttpGet]
    public async Task<IActionResult> GetByBrandId(
        Guid brandId,
        CancellationToken cancellationToken)
    {
        var queries = await _monitoringQueryService
            .GetExecutionRequestsAsync(brandId, cancellationToken);

        return Ok(queries);
    }
}

