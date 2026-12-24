using FIAP.X.Shared.Results;
using Microsoft.AspNetCore.Mvc;

namespace FIAP.X.VideoService.API.Extensions;

public static class ResultExtensions
{
    public static ActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller, Func<T, ActionResult>? onSuccess = null) where T : notnull
    {
        if (result.IsSuccess)
            return onSuccess is null ? controller.Ok(result.Value) : onSuccess(result.Value);

        var error = result.Error;
        return error.Code switch
        {
            ErrorCode.BadRequest => controller.BadRequest(error),
            ErrorCode.Unauthorized => controller.Unauthorized(),
            ErrorCode.Forbidden => controller.StatusCode(StatusCodes.Status403Forbidden, error),
            ErrorCode.NotFound => controller.NotFound(error),
            ErrorCode.Conflict => controller.Conflict(error),
            ErrorCode.UnprocessableEntity => controller.UnprocessableEntity(error),
            _ => controller.Problem(statusCode: StatusCodes.Status500InternalServerError, detail: error.Description)
        };
    }
}