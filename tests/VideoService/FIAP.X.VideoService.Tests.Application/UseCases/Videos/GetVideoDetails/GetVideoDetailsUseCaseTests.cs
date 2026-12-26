using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.GetVideoDetails;

public sealed class GetVideoDetailsUseCaseTests
{
    private readonly Video _video = Video.Create(Guid.NewGuid(), "owner", "film.mp4", "uploads/film.mp4", 256, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Returns_processing_times_and_frames_without_including_queue_time()
    {
        using var source = new CancellationTokenSource();
        var start = _video.UploadedAt.AddMinutes(1);
        var finish = start.AddMilliseconds(1750);
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid()) { StartedAt = start });
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "frames.zip", 12) { FinishedAt = finish });
        var repository = new TestRepository(_video);

        var result = await new GetVideoDetailsUseCase(repository).ExecuteAsync(new(_video.Id, _video.OwnerId), source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(source.Token, repository.Token);
        var details = result.Value;
        Assert.Equal(_video.Id, details.VideoId);
        Assert.Equal(_video.OriginalName, details.OriginalName);
        Assert.Equal(_video.SizeBytes, details.SizeBytes);
        Assert.Equal(_video.UploadedAt, details.UploadedAt);
        Assert.Equal("Completed", details.Status);
        Assert.Equal(12, details.FrameCount);
        Assert.True(details.ZipAvailable);
        Assert.Null(details.FailureReason);
        Assert.Equal(start, details.ProcessingStartedAt);
        Assert.Equal(finish, details.ProcessingFinishedAt);
        Assert.Equal(1.75, details.ProcessingDurationSeconds);
    }

    [Theory]
    [InlineData(VideoStatus.Pending)]
    [InlineData(VideoStatus.Processing)]
    [InlineData(VideoStatus.Failed)]
    public async Task Only_failed_videos_include_a_failure_reason(VideoStatus status)
    {
        if (status != VideoStatus.Pending)
            _video.ApplyProcessingUpdate(new VideoProcessing(status, Guid.NewGuid(), FailureReason: "Invalid video"));

        var result = await new GetVideoDetailsUseCase(new TestRepository(_video)).ExecuteAsync(new(_video.Id, _video.OwnerId));

        Assert.True(result.IsSuccess);
        Assert.Equal(status.ToString(), result.Value.Status);
        Assert.Equal(status == VideoStatus.Failed ? "Invalid video" : null, result.Value.FailureReason);
        Assert.False(result.Value.ZipAvailable);
        Assert.Null(result.Value.FrameCount);
        Assert.Null(result.Value.ProcessingDurationSeconds);
    }

    [Fact]
    public async Task Does_not_infer_times_or_archive_availability_for_incomplete_historical_data()
    {
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), FrameCount: 3));

        var result = await new GetVideoDetailsUseCase(new TestRepository(_video)).ExecuteAsync(new(_video.Id, _video.OwnerId));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ProcessingStartedAt);
        Assert.Null(result.Value.ProcessingFinishedAt);
        Assert.Null(result.Value.ProcessingDurationSeconds);
        Assert.False(result.Value.ZipAvailable);
    }

    [Fact]
    public async Task Rejects_invalid_identifiers_before_querying_the_repository()
    {
        var repository = new TestRepository(_video);
        var useCase = new GetVideoDetailsUseCase(repository);

        Assert.Equal(ErrorCode.Unauthorized, (await useCase.ExecuteAsync(new(_video.Id, " "))).Error.Code);
        Assert.Equal(ErrorCode.Unauthorized, (await useCase.ExecuteAsync(new(_video.Id, new string('a', 256)))).Error.Code);
        Assert.Equal(ErrorCode.BadRequest, (await useCase.ExecuteAsync(new(Guid.Empty, _video.OwnerId))).Error.Code);
        Assert.Null(repository.Token);
    }

    [Fact]
    public async Task Treats_missing_and_other_owners_videos_as_not_found()
    {
        var useCase = new GetVideoDetailsUseCase(new TestRepository(_video));

        Assert.Equal(ErrorCode.NotFound, (await useCase.ExecuteAsync(new(Guid.NewGuid(), _video.OwnerId))).Error.Code);
        Assert.Equal(ErrorCode.NotFound, (await useCase.ExecuteAsync(new(_video.Id, "other"))).Error.Code);
    }

    private sealed class TestRepository(Video video) : IVideoRepository
    {
        public CancellationToken? Token { get; private set; }

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            return Task.FromResult(video.Id == videoId && video.OwnerId == ownerId ? video : null);
        }

        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
