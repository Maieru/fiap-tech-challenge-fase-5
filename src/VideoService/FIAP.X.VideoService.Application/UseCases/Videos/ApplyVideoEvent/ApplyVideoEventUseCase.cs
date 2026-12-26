using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using System.Text.Json;

namespace FIAP.X.VideoService.Application.UseCases.Videos.ApplyVideoEvent;

public sealed class ApplyVideoEventUseCase(IVideoRepository videoRepository) : IApplyVideoEventUseCase
{
    public async Task<Result<ApplyVideoEventResponse>> ExecuteAsync(ApplyVideoEventCommand command, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(command.Key, out var videoId) || videoId == Guid.Empty || string.IsNullOrWhiteSpace(command.Payload))
            return Result<ApplyVideoEventResponse>.Failure(Error.BadRequest("A video key and event payload are required."));

        VideoProcessing? update;
        try
        {
            var message = JsonSerializer.Deserialize<VideoMessage<JsonElement>>(command.Payload, JsonSerializerOptions.Web);
            if (message is null || message.VideoId != videoId || message.MessageId == Guid.Empty || message.Data.ValueKind != JsonValueKind.Object)
                return Result<ApplyVideoEventResponse>.Failure(Error.BadRequest("Invalid video event envelope or mismatched key."));

            update = ReadUpdate(message);
        }
        catch (JsonException)
        {
            return Result<ApplyVideoEventResponse>.Failure(Error.BadRequest("Invalid video event JSON."));
        }

        if (update is null)
            return Result<ApplyVideoEventResponse>.Failure(Error.BadRequest("Incomplete or unsupported video event."));

        if (!await videoRepository.ApplyProcessingUpdateAsync(videoId, update, cancellationToken))
            return Result<ApplyVideoEventResponse>.Failure(Error.NotFound("Video not found."));

        return Result<ApplyVideoEventResponse>.Success(new ApplyVideoEventResponse(videoId));
    }

    private static VideoProcessing? ReadUpdate(VideoMessage<JsonElement> message)
    {
        switch (message.Type)
        {
            case nameof(VideoProcessingStarted):
                var started = message.Data.Deserialize<VideoProcessingStarted>(JsonSerializerOptions.Web)!;
                if (started.StartedAt == default)
                    return null;

                return new VideoProcessing(VideoStatus.Processing, message.MessageId)
                {
                    StartedAt = started.StartedAt.ToUniversalTime()
                };

            case nameof(VideoProcessingCompleted):
                var completed = message.Data.Deserialize<VideoProcessingCompleted>(JsonSerializerOptions.Web)!;
                if (completed.CompletedAt == default || completed.FrameCount <= 0 || string.IsNullOrWhiteSpace(completed.ZipPath))
                    return null;

                return new VideoProcessing(VideoStatus.Completed, message.MessageId, completed.ZipPath, completed.FrameCount)
                {
                    FinishedAt = completed.CompletedAt.ToUniversalTime()
                };

            case nameof(VideoProcessingFailed):
                var failed = message.Data.Deserialize<VideoProcessingFailed>(JsonSerializerOptions.Web)!;
                if (failed.FailedAt == default || string.IsNullOrWhiteSpace(failed.Reason) || string.IsNullOrWhiteSpace(failed.ErrorCode))
                    return null;

                return new VideoProcessing(VideoStatus.Failed, message.MessageId, FailureReason: failed.Reason)
                {
                    FinishedAt = failed.FailedAt.ToUniversalTime()
                };

            default:
                return null;
        }
    }
}