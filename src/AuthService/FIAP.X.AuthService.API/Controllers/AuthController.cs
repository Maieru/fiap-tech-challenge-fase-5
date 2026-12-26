using FIAP.X.AuthService.API.Extensions;
using FIAP.X.AuthService.Application.UseCases.Users.CreateAccount;
using FIAP.X.AuthService.Application.UseCases.Users.Login;
using FIAP.X.Shared.Results;
using Microsoft.AspNetCore.Mvc;

namespace FIAP.X.AuthService.API.Controllers;

[ApiController]
[Route("auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType<CreateAccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<Error>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateAccountResponse>> Register([FromBody] CreateAccountCommand command, [FromServices] ICreateAccountUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(command, cancellationToken);
        return result.ToActionResult(this, account => StatusCode(StatusCodes.Status201Created, account));
    }

    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginCommand command, [FromServices] ILoginUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(command, cancellationToken);
        return result.ToActionResult(this);
    }
}