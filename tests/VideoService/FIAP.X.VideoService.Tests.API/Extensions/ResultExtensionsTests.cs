using FIAP.X.Shared.Results;
using FIAP.X.VideoService.API.Controllers;
using FIAP.X.VideoService.API.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Xunit;

namespace FIAP.X.VideoService.Tests.API.Extensions;

public sealed class ResultExtensionsTests
{
    private readonly VideosController _controller = new();

    [Fact]
    public void Returns_ok_with_the_value_by_default()
    {
        var result = Result<string>.Success("video");

        var response = Assert.IsType<OkObjectResult>(result.ToActionResult(_controller));

        Assert.Equal(result.Value, response.Value);
    }

    [Fact]
    public void Uses_the_action_success_response_when_provided()
    {
        var video = new { VideoId = Guid.NewGuid() };
        var result = Result<object>.Success(video);

        var response = Assert.IsType<AcceptedResult>(result.ToActionResult(_controller, _controller.Accepted));

        Assert.Same(video, response.Value);
    }

    [Theory]
    [InlineData(ErrorCode.BadRequest, 400)]
    [InlineData(ErrorCode.Unauthorized, 401)]
    [InlineData(ErrorCode.Forbidden, 403)]
    [InlineData(ErrorCode.NotFound, 404)]
    [InlineData(ErrorCode.Conflict, 409)]
    [InlineData(ErrorCode.UnprocessableEntity, 422)]
    [InlineData(ErrorCode.InternalServerError, 500)]
    public void Maps_errors_without_invoking_the_success_response(ErrorCode code, int status)
    {
        var result = Result<string>.Failure(new Error("Video error", code));

        var response = result.ToActionResult(_controller, _ => throw new InvalidOperationException());

        Assert.Equal(status, Assert.IsType<IStatusCodeActionResult>(response, exactMatch: false).StatusCode);
    }
}
