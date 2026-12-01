using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/statistics")]
[Produces("application/json")]
public sealed class StatisticsController(IStatisticsStore statisticsStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ApiStatistics>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ApiStatistics>> Get() => Ok(statisticsStore.GetAll());
}