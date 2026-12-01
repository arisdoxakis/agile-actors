using ApiAggregator.Api.Contracts;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/aggregation")]
[Produces("application/json")]
public sealed class AggregationController(IAggregationService aggregationService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AggregationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AggregationResponse>> Get([FromQuery] AggregationRequest request, CancellationToken cancellationToken) => Ok(await aggregationService.AggregateAsync(request.ToQuery(), cancellationToken));

    [HttpGet("sources")]
    [ProducesResponseType<IReadOnlyCollection<string>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<string>> GetSources() => Ok(aggregationService.AvailableSources);
}