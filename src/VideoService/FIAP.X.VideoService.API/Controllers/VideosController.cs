using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FIAP.X.VideoService.API.Controllers;

public sealed class UploadVideoForm
{
    public IFormFile? Video { get; init; }
}

[ApiController]
[Authorize]
[Route("videos")]
public sealed class VideosController(IUploadVideoUseCase uploadVideoUseCase) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(VideoUploadLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = VideoUploadLimits.MaxRequestBytes)]
    public async Task<ActionResult<UploadVideoResponse>> Upload([FromForm] UploadVideoForm form, CancellationToken cancellationToken)
    {
        var ownerId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(ownerId))
            return Unauthorized();

        if (form.Video is null)
            return BadRequest(Error.BadRequest("Send the file in the 'video' form field."));

        await using var stream = form.Video.OpenReadStream();
        var command = new UploadVideoCommand
        {
            OwnerId = ownerId,
            FileName = form.Video.FileName,
            Length = form.Video.Length,
            Content = stream
        };
        var result = await uploadVideoUseCase.ExecuteAsync(command, cancellationToken);
        if (result.IsSuccess)
            return Accepted(result.Value);

        return result.Error.Code switch
        {
            ErrorCode.BadRequest => BadRequest(result.Error),
            ErrorCode.Unauthorized => Unauthorized(),
            _ => Problem(statusCode: StatusCodes.Status500InternalServerError, detail: result.Error.Description)
        };
    }
}