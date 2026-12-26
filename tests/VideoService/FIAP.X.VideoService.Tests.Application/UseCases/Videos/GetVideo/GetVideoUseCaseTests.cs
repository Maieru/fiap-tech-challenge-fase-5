using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.GetVideo;

public sealed class GetVideoUseCaseTests
{
    private static readonly Video UploadedVideo = Video.Create(Guid.NewGuid(), "owner", "original.mp4", "uploads/object.mp4", 3, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Returns_the_original_name_and_open_stream_to_the_owner()
    {
        using var stream = new MemoryStream([1, 2, 3]);
        var storage = new TestStorage(Result<Stream>.Success(stream));
        var useCase = new GetVideoUseCase(new TestRepository(UploadedVideo), storage);

        var result = await useCase.ExecuteAsync(new GetVideoCommand { VideoId = UploadedVideo.Id, OwnerId = UploadedVideo.OwnerId });

        Assert.True(result.IsSuccess);
        Assert.Equal(UploadedVideo.OriginalName, result.Value.FileName);
        Assert.Same(stream, result.Value.Content);
        Assert.Equal(UploadedVideo.ObjectKey, storage.OpenedKey);
    }

    [Theory]
    [InlineData("another-user", false)]
    [InlineData("owner", true)]
    public async Task Returns_not_found_without_opening_storage_for_a_video_unavailable_to_the_user(string ownerId, bool missingVideo)
    {
        var storage = new TestStorage(Result<Stream>.Success(Stream.Null));
        var useCase = new GetVideoUseCase(new TestRepository(UploadedVideo), storage);
        var videoId = missingVideo ? Guid.NewGuid() : UploadedVideo.Id;

        var result = await useCase.ExecuteAsync(new GetVideoCommand { VideoId = videoId, OwnerId = ownerId });

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.NotFound, result.Error.Code);
        Assert.Null(storage.OpenedKey);
    }

    [Fact]
    public async Task Returns_not_found_when_the_original_is_missing()
    {
        var storage = new TestStorage(Result<Stream>.Failure(Error.NotFound("Video not found.")));
        var useCase = new GetVideoUseCase(new TestRepository(UploadedVideo), storage);

        var result = await useCase.ExecuteAsync(new GetVideoCommand { VideoId = UploadedVideo.Id, OwnerId = UploadedVideo.OwnerId });

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.NotFound, result.Error.Code);
    }

    private sealed class TestRepository(Video video) : IVideoRepository
    {
        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken)
        {
            return Task.FromResult(video.Id == videoId && video.OwnerId == ownerId ? video : null);
        }

        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class TestStorage(Result<Stream> content) : IVideoStorage
    {
        public Task<Error> DeleteVideoAsync(Guid videoId, string originalKey, CancellationToken cancellationToken) => throw new NotSupportedException();

        public string? OpenedKey { get; private set; }

        public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
        {
            OpenedKey = key;
            return Task.FromResult(content);
        }

        public Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DeleteAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
