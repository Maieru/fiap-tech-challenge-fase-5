using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using System.Text.Json;

namespace FIAP.X.VideoProcessor.Application;

public static class VideoCommandReader
{
    public static Result<VideoMessage<ProcessVideo>> Read(string? key, string? value)
    {
        VideoMessage<ProcessVideo>? command;
        try
        {
            command = value is null ? null : JsonSerializer.Deserialize<VideoMessage<ProcessVideo>>(value, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return Result<VideoMessage<ProcessVideo>>.Failure(Error.BadRequest("Invalid command JSON."));
        }

        if (command is null || command.Type != nameof(ProcessVideo) || command.MessageId == Guid.Empty ||
            command.VideoId == Guid.Empty || command.Data is null || command.Data.RequestedAt == default ||
            string.IsNullOrWhiteSpace(command.Data.VideoPath))
        {
            return Result<VideoMessage<ProcessVideo>>.Failure(Error.BadRequest("Incomplete or unsupported video command."));
        }

        if (!Guid.TryParse(key, out var keyId) || command.VideoId != keyId)
            return Result<VideoMessage<ProcessVideo>>.Failure(Error.BadRequest("The Kafka key must match the videoId."));

        return Result<VideoMessage<ProcessVideo>>.Success(command);
    }
}