using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.UploadVideo;

public sealed class UploadVideoUseCaseTests
{
    [Fact]
    public async Task Uploads_the_original_before_saving_the_pending_video()
    {
        var storage = new TestStorage();
        var repository = new TestRepository
        {
            OnAdd = video => Assert.Equal(video.ObjectKey, storage.UploadedKey)
        };
        using var content = new MemoryStream([1, 2, 3]);
        var command = CreateCommand("user-42", "folder\\sample.MP4", content.Length, content);

        var result = await new UploadVideoUseCase(storage, repository).ExecuteAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal("Pending", result.Value.Status);
        Assert.NotNull(repository.Video);
        Assert.Equal(result.Value.VideoId, repository.Video.Id);
        Assert.Equal("user-42", repository.Video.OwnerId);
        Assert.Equal("owner@example.com", repository.Video.NotificationEmail);
        Assert.Equal("sample.MP4", repository.Video.OriginalName);
        Assert.Equal(VideoStatus.Pending, repository.Video.Status);
        Assert.Equal($"uploads/{result.Value.VideoId:D}.mp4", repository.Video.ObjectKey);
        Assert.Equal(3, repository.Video.SizeBytes);
    }

    [Theory]
    [InlineData("", "video.mp4", 5, ErrorCode.Unauthorized)]
    [InlineData("user-42", "video.txt", 5, ErrorCode.BadRequest)]
    [InlineData("user-42", "video.mp4", 0, ErrorCode.BadRequest)]
    [InlineData("user-42", "video.mp4", VideoUploadLimits.MaxVideoBytes + 1, ErrorCode.BadRequest)]
    public async Task Rejects_invalid_uploads_before_touching_storage_or_database(
        string ownerId, string fileName, long length, ErrorCode expected)
    {
        var storage = new TestStorage();
        var repository = new TestRepository();

        var result = await new UploadVideoUseCase(storage, repository)
            .ExecuteAsync(CreateCommand(ownerId, fileName, length, Stream.Null));

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error.Code);
        Assert.Null(storage.UploadedKey);
        Assert.Null(repository.Video);
    }

    [Fact]
    public async Task Does_not_record_a_video_when_storage_rejects_the_upload()
    {
        var storage = new TestStorage { UploadResult = Error.InternalServerError("Object storage unavailable") };
        var repository = new TestRepository();

        var result = await new UploadVideoUseCase(storage, repository)
            .ExecuteAsync(CreateCommand("user-42", "video.mp4", 5, Stream.Null));

        Assert.False(result.IsSuccess);
        Assert.Equal(storage.UploadResult, result.Error);
        Assert.Null(repository.Video);
    }

    [Fact]
    public async Task Cleans_up_the_original_after_a_confirmed_database_rejection()
    {
        var storage = new TestStorage();
        var repository = new TestRepository { AddResult = false };

        var result = await new UploadVideoUseCase(storage, repository)
            .ExecuteAsync(CreateCommand("user-42", "video.mp4", 5, Stream.Null));

        Assert.False(result.IsSuccess);
        Assert.Equal(Error.InternalServerError("The video upload could not be registered."), result.Error);
        Assert.NotNull(storage.DeletedKey);
        Assert.Equal(storage.UploadedKey, storage.DeletedKey);
    }

    [Fact]
    public async Task Preserves_the_original_when_the_database_commit_outcome_is_uncertain()
    {
        var storage = new TestStorage();
        var repository = new TestRepository { OnAdd = _ => throw new IOException("Connection lost") };

        await Assert.ThrowsAsync<IOException>(() => new UploadVideoUseCase(storage, repository)
            .ExecuteAsync(CreateCommand("user-42", "video.mp4", 5, Stream.Null)));

        Assert.NotNull(storage.UploadedKey);
        Assert.Null(storage.DeletedKey);
    }

    private static UploadVideoCommand CreateCommand(string ownerId, string fileName, long length, Stream content)
    {
        return new UploadVideoCommand
        {
            OwnerId = ownerId,
            NotificationEmail = "owner@example.com",
            FileName = fileName,
            Length = length,
            Content = content
        };
    }

    private sealed class TestStorage : IVideoStorage
    {
        public Task<Error> DeleteVideoAsync(Guid videoId, string originalKey, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Error UploadResult { get; init; } = Error.None;
        public string? UploadedKey { get; private set; }
        public string? DeletedKey { get; private set; }

        public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken)
        {
            UploadedKey = key;
            return Task.FromResult(UploadResult);
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken)
        {
            DeletedKey = key;
            return Task.CompletedTask;
        }
    }

    private sealed class TestRepository : IVideoRepository
    {
        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public bool AddResult { get; init; } = true;
        public Action<Video>? OnAdd { get; init; }
        public Video? Video { get; private set; }

        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken)
        {
            OnAdd?.Invoke(video);
            Video = video;
            return Task.FromResult(AddResult);
        }
    }
}
