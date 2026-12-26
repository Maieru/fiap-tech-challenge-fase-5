using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.GetVideoZip;

public sealed class GetVideoZipUseCaseTests
{
    private const string ZipPath = "outputs/frames.zip";
    private readonly Video _video = Video.Create(Guid.NewGuid(), "owner", "my.video.mp4", "uploads/original.mp4", 42, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Opens_the_processed_zip_for_the_owner_and_preserves_the_base_name()
    {
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), ZipPath, 2));
        using var stream = new MemoryStream([1, 2, 3]);
        using var source = new CancellationTokenSource();
        var repository = new TestRepository(_video);
        var storage = new TestStorage(Result<Stream>.Success(stream));
        var command = new GetVideoZipCommand { VideoId = _video.Id, OwnerId = _video.OwnerId };

        var result = await new GetVideoZipUseCase(repository, storage).ExecuteAsync(command, source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal("my.video.zip", result.Value.FileName);
        Assert.Same(stream, result.Value.Content);
        Assert.True(result.Value.Content.CanRead);
        Assert.Equal(ZipPath, storage.OpenedKey);
        Assert.Equal(source.Token, repository.ReceivedToken);
        Assert.Equal(source.Token, storage.ReceivedToken);
    }

    [Theory]
    [InlineData(VideoStatus.Pending, null)]
    [InlineData(VideoStatus.Processing, ZipPath)]
    [InlineData(VideoStatus.Failed, ZipPath)]
    [InlineData(VideoStatus.Completed, null)]
    [InlineData(VideoStatus.Completed, " ")]
    public async Task Rejects_unavailable_archives_before_opening_storage(VideoStatus status, string? zipPath)
    {
        _video.ApplyProcessingUpdate(new VideoProcessing(status, Guid.NewGuid(), zipPath));
        var storage = new TestStorage(Result<Stream>.Success(Stream.Null));
        var useCase = new GetVideoZipUseCase(new TestRepository(_video), storage);

        var result = await useCase.ExecuteAsync(new GetVideoZipCommand { VideoId = _video.Id, OwnerId = _video.OwnerId });

        Assert.Equal(ErrorCode.Conflict, result.Error.Code);
        Assert.Null(storage.OpenedKey);
    }

    [Theory]
    [InlineData("another-user", false)]
    [InlineData("owner", true)]
    public async Task Hides_foreign_and_missing_videos_without_opening_storage(string ownerId, bool missing)
    {
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), ZipPath, 2));
        var storage = new TestStorage(Result<Stream>.Success(Stream.Null));
        var useCase = new GetVideoZipUseCase(new TestRepository(_video), storage);
        var videoId = missing ? Guid.NewGuid() : _video.Id;

        var result = await useCase.ExecuteAsync(new GetVideoZipCommand { VideoId = videoId, OwnerId = ownerId });

        Assert.Equal(ErrorCode.NotFound, result.Error.Code);
        Assert.Null(storage.OpenedKey);
    }

    [Theory]
    [InlineData(" ", false, ErrorCode.Unauthorized)]
    [InlineData("owner", true, ErrorCode.BadRequest)]
    public async Task Rejects_invalid_identifiers_before_lookup(string ownerId, bool emptyId, ErrorCode expected)
    {
        var repository = new TestRepository(_video);
        var storage = new TestStorage(Result<Stream>.Success(Stream.Null));
        var command = new GetVideoZipCommand { VideoId = emptyId ? Guid.Empty : _video.Id, OwnerId = ownerId };

        var result = await new GetVideoZipUseCase(repository, storage).ExecuteAsync(command);

        Assert.Equal(expected, result.Error.Code);
        Assert.Null(repository.ReceivedToken);
        Assert.Null(storage.OpenedKey);
    }

    [Fact]
    public async Task Propagates_a_missing_zip_without_falling_back_to_the_original()
    {
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), ZipPath, 2));
        var error = Error.NotFound("ZIP missing.");
        var storage = new TestStorage(Result<Stream>.Failure(error));
        var useCase = new GetVideoZipUseCase(new TestRepository(_video), storage);

        var result = await useCase.ExecuteAsync(new GetVideoZipCommand { VideoId = _video.Id, OwnerId = _video.OwnerId });

        Assert.Equal(error, result.Error);
        Assert.Equal(ZipPath, storage.OpenedKey);
    }

    private sealed class TestRepository(Video video) : IVideoRepository
    {
        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public CancellationToken? ReceivedToken { get; private set; }

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken)
        {
            ReceivedToken = cancellationToken;
            return Task.FromResult(video.Id == videoId && video.OwnerId == ownerId ? video : null);
        }

        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class TestStorage(Result<Stream> content) : IVideoStorage
    {
        public Task<Error> DeleteVideoAsync(Guid videoId, string originalKey, CancellationToken cancellationToken) => throw new NotSupportedException();

        public string? OpenedKey { get; private set; }
        public CancellationToken? ReceivedToken { get; private set; }

        public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
        {
            OpenedKey = key;
            ReceivedToken = cancellationToken;
            return Task.FromResult(content);
        }

        public Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DeleteAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
