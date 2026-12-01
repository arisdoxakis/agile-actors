using ApiAggregator.Api.Contracts;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("token")]
    [ProducesResponseType<AuthToken>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthToken>> CreateToken(LoginRequest request, CancellationToken cancellationToken)
    {
        var token = await authService.LoginAsync(request.Username, request.Password, cancellationToken);

        return token is null
            ? Problem(title: "Invalid username or password.", statusCode: StatusCodes.Status401Unauthorized)
            : Ok(token);
    }
}