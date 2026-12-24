using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FIAP.X.VideoService.API.Controllers;

[ApiController]
[Authorize]
public abstract class AuthController : ControllerBase, IAsyncActionFilter
{
    protected string UserId { get; private set; } = string.Empty;

    async Task IAsyncActionFilter.OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var userId = User.FindFirst("sub")?.Value;

        if (string.IsNullOrWhiteSpace(userId))
        {
            context.Result = Unauthorized();
            return;
        }

        UserId = userId;
        _ = await next();
    }
}