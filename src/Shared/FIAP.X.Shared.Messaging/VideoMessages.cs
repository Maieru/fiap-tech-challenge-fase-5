namespace FIAP.X.Shared.Messaging;

public static class VideoTopics
{
    public const string Commands = "video.commands";
    public const string Events = "video.events";
    public const string InvalidCommands = "video.commands.dlq";
    public const string InvalidEvents = "video.events.dlq";
}

public sealed record VideoMessage<T>(Guid MessageId, Guid VideoId, string Type, T Data)
{
    public static VideoMessage<T> Create(Guid videoId, T data) => new(Guid.NewGuid(), videoId, typeof(T).Name, data);
}

public sealed record ProcessVideo(string VideoPath, DateTimeOffset RequestedAt);

public sealed record VideoProcessingStarted(DateTimeOffset StartedAt);

public sealed record VideoProcessingCompleted(string ZipPath, int FrameCount, DateTimeOffset CompletedAt);

public sealed record VideoProcessingFailed(string ErrorCode, string Reason, DateTimeOffset FailedAt);

public sealed record RejectedVideoCommand(string? Key, string? Value, int Partition, long Offset, string Reason);