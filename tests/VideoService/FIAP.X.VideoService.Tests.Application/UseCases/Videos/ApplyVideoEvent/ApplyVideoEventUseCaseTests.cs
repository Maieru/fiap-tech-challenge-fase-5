using System.Text.Json;
using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.UseCases.Videos.ApplyVideoEvent;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.ApplyVideoEvent;

public sealed class ApplyVideoEventUseCaseTests
{
    private readonly Guid _videoId = Guid.NewGuid();
    private readonly TestRepository _repository = new();

    [Fact]
    public async Task Applies_the_start_event_to_the_matching_video()
    {
        using var source = new CancellationTokenSource();
        var started = VideoMessage<VideoProcessingStarted>.Create(_videoId, new(DateTimeOffset.UtcNow));

        var result = await new ApplyVideoEventUseCase(_repository).ExecuteAsync(Command(started), source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(_videoId, result.Value.VideoId);
        Assert.Equal(_videoId, _repository.VideoId);
        Assert.Equal(new VideoProcessing(VideoStatus.Processing, started.MessageId) { StartedAt = started.Data.StartedAt }, _repository.Update);
        Assert.Equal(source.Token, _repository.Token);
    }

    [Fact]
    public async Task Saves_the_archive_key_and_frame_count_from_a_completion()
    {
        var completed = VideoMessage<VideoProcessingCompleted>.Create(_videoId, new("outputs/test.zip", 7, DateTimeOffset.UtcNow));

        var result = await new ApplyVideoEventUseCase(_repository).ExecuteAsync(Command(completed));

        Assert.True(result.IsSuccess);
        Assert.Equal(new VideoProcessing(VideoStatus.Completed, completed.MessageId, "outputs/test.zip", 7)
        {
            FinishedAt = completed.Data.CompletedAt
        }, _repository.Update);
    }

    [Fact]
    public async Task Saves_the_failure_reason()
    {
        var failed = VideoMessage<VideoProcessingFailed>.Create(_videoId, new("NotFound", "Missing object", DateTimeOffset.UtcNow));

        var result = await new ApplyVideoEventUseCase(_repository).ExecuteAsync(Command(failed));

        Assert.True(result.IsSuccess);
        Assert.Equal(new VideoProcessing(VideoStatus.Failed, failed.MessageId, FailureReason: "Missing object")
        {
            FinishedAt = failed.Data.FailedAt
        }, _repository.Update);
    }

    [Fact]
    public async Task Returns_not_found_for_an_unknown_video()
    {
        _repository.Exists = false;
        var started = VideoMessage<VideoProcessingStarted>.Create(_videoId, new(DateTimeOffset.UtcNow));

        var result = await new ApplyVideoEventUseCase(_repository).ExecuteAsync(Command(started));

        Assert.Equal(ErrorCode.NotFound, result.Error.Code);
    }

    [Fact]
    public async Task Rejects_invalid_events_without_updating_the_video()
    {
        var started = VideoMessage<VideoProcessingStarted>.Create(_videoId, new(DateTimeOffset.UtcNow));
        var incomplete = VideoMessage<VideoProcessingCompleted>.Create(_videoId, new("", 0, DateTimeOffset.UtcNow));
        ApplyVideoEventCommand[] invalid =
        [
            new(null, null),
            new(_videoId.ToString(), "{"),
            Command(started) with { Key = Guid.NewGuid().ToString() },
            Command(started with { MessageId = Guid.Empty }),
            Command(started with { Type = "Unknown" }),
            Command(incomplete)
        ];

        foreach (var command in invalid)
        {
            var result = await new ApplyVideoEventUseCase(_repository).ExecuteAsync(command);
            Assert.Equal(ErrorCode.BadRequest, result.Error.Code);
        }

        Assert.Null(_repository.Update);
    }

    private static ApplyVideoEventCommand Command<T>(VideoMessage<T> message)
    {
        return new ApplyVideoEventCommand(message.VideoId.ToString(), JsonSerializer.Serialize(message, JsonSerializerOptions.Web));
    }

    private sealed class TestRepository : IVideoRepository
    {
        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public bool Exists { get; set; } = true;
        public VideoProcessing? Update { get; private set; }
        public Guid VideoId { get; private set; }
        public CancellationToken Token { get; private set; }

        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken)
        {
            VideoId = videoId;
            Update = update;
            Token = cancellationToken;
            return Task.FromResult(Exists);
        }

        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
