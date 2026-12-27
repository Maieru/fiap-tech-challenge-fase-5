using FIAP.X.Shared.Results;
using FIAP.X.VideoService.API.Extensions;
using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Application.UseCases.Videos.DeleteVideo;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;
using FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;
using FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;
using Microsoft.AspNetCore.Mvc;

namespace FIAP.X.VideoService.API.Controllers;

public sealed class UploadVideoForm
{
    public IFormFile? Video { get; init; }
}

[Route("videos")]
public sealed class VideosController : AuthController
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ListVideosResponse>> List([FromServices] IListVideosUseCase listVideosUseCase, CancellationToken cancellationToken)
    {
        var result = await listVideosUseCase.ExecuteAsync(new ListVideosCommand { OwnerId = UserId }, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{videoId}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, "application/octet-stream")]
    [ProducesResponseType<Error>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid videoId, [FromServices] IGetVideoUseCase getVideoUseCase, CancellationToken cancellationToken)
    {
        var result = await getVideoUseCase.ExecuteAsync(new GetVideoCommand { VideoId = videoId, OwnerId = UserId }, cancellationToken);
        return result.ToActionResult(this, video => File(video.Content, "application/octet-stream", video.FileName));
    }

    [HttpGet("{videoId}/details")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<Error>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetVideoDetailsResponse>> Details(Guid videoId, [FromServices] IGetVideoDetailsUseCase getVideoDetailsUseCase, CancellationToken cancellationToken)
    {
        var result = await getVideoDetailsUseCase.ExecuteAsync(new GetVideoDetailsCommand(videoId, UserId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{videoId}/download")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, "application/zip")]
    [ProducesResponseType<Error>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<Error>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Download(Guid videoId, [FromServices] IGetVideoZipUseCase getVideoZipUseCase, CancellationToken cancellationToken)
    {
        var result = await getVideoZipUseCase.ExecuteAsync(new GetVideoZipCommand { VideoId = videoId, OwnerId = UserId }, cancellationToken);
        return result.ToActionResult(this, zip => File(zip.Content, "application/zip", zip.FileName));
    }

    [HttpDelete("{videoId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<Error>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid videoId, [FromServices] IDeleteVideoUseCase deleteVideoUseCase, CancellationToken cancellationToken)
    {
        var result = await deleteVideoUseCase.ExecuteAsync(new DeleteVideoCommand(videoId, UserId), cancellationToken);
        return result.ToActionResult(this, _ => NoContent());
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(VideoUploadLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = VideoUploadLimits.MaxRequestBytes)]
    public async Task<ActionResult<UploadVideoResponse>> Upload([FromForm] UploadVideoForm form, [FromServices] IUploadVideoUseCase uploadVideoUseCase, CancellationToken cancellationToken)
    {
        if (form.Video is null)
            return BadRequest(Error.BadRequest("Send the file in the 'video' form field."));

        await using var stream = form.Video.OpenReadStream();
        var command = new UploadVideoCommand
        {
            OwnerId = UserId,
            NotificationEmail = User.FindFirst("email")?.Value,
            FileName = form.Video.FileName,
            Length = form.Video.Length,
            Content = stream
        };
        var result = await uploadVideoUseCase.ExecuteAsync(command, cancellationToken);
        return result.ToActionResult(this, Accepted);
    }
}