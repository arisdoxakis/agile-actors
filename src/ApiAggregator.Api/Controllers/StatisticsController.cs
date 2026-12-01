using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Route("api/statistics")]
[Produces("application/json")]
public sealed class StatisticsController(IStatisticsStore statisticsStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ApiStatistics>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ApiStatistics>> Get() => Ok(statisticsStore.GetAll());
}