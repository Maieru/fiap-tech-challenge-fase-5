using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.DeleteVideo;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.DeleteVideo;

public sealed class DeleteVideoUseCaseTests
{
    private readonly Video _video = Video.Create(Guid.NewGuid(), "owner", "film.mp4", "uploads/film.mp4", 1, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(VideoStatus.Pending)]
    [InlineData(VideoStatus.Processing)]
    [InlineData(VideoStatus.Completed)]
    [InlineData(VideoStatus.Failed)]
    public async Task Removes_the_objects_before_the_record_in_any_state(VideoStatus status)
    {
        using var source = new CancellationTokenSource();
        _video.ApplyProcessingUpdate(new VideoProcessing(status, Guid.NewGuid()));
        var dependencies = new TestDependencies(_video, source.Token);

        var result = await new DeleteVideoUseCase(dependencies, dependencies)
            .ExecuteAsync(new(_video.Id, _video.OwnerId), source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(_video.Id, result.Value.VideoId);
        Assert.Equal(["lookup", "storage", "delete"], dependencies.Calls);
    }

    [Fact]
    public async Task Rejects_invalid_identifiers_before_accessing_data()
    {
        var dependencies = new TestDependencies(_video);
        var useCase = new DeleteVideoUseCase(dependencies, dependencies);

        Assert.Equal(ErrorCode.Unauthorized, (await useCase.ExecuteAsync(new(_video.Id, " "))).Error.Code);
        Assert.Equal(ErrorCode.Unauthorized, (await useCase.ExecuteAsync(new(_video.Id, new string('a', 256)))).Error.Code);
        Assert.Equal(ErrorCode.BadRequest, (await useCase.ExecuteAsync(new(Guid.Empty, _video.OwnerId))).Error.Code);
        Assert.Empty(dependencies.Calls);
    }

    [Fact]
    public async Task Does_not_delete_anything_for_an_unknown_video_or_another_owner()
    {
        var dependencies = new TestDependencies(_video);
        var useCase = new DeleteVideoUseCase(dependencies, dependencies);

        Assert.Equal(ErrorCode.NotFound, (await useCase.ExecuteAsync(new(Guid.NewGuid(), _video.OwnerId))).Error.Code);
        Assert.Equal(ErrorCode.NotFound, (await useCase.ExecuteAsync(new(_video.Id, "other"))).Error.Code);
        Assert.Equal(["lookup", "lookup"], dependencies.Calls);
    }

    [Fact]
    public async Task Keeps_the_record_for_retry_when_storage_fails()
    {
        var dependencies = new TestDependencies(_video) { StorageError = Error.InternalServerError("Storage unavailable") };

        var result = await new DeleteVideoUseCase(dependencies, dependencies).ExecuteAsync(new(_video.Id, _video.OwnerId));

        Assert.Equal(dependencies.StorageError, result.Error);
        Assert.Equal(["lookup", "storage"], dependencies.Calls);
    }

    [Fact]
    public async Task Returns_not_found_if_a_concurrent_delete_removed_the_record()
    {
        var dependencies = new TestDependencies(_video) { Deleted = false };

        var result = await new DeleteVideoUseCase(dependencies, dependencies).ExecuteAsync(new(_video.Id, _video.OwnerId));

        Assert.Equal(ErrorCode.NotFound, result.Error.Code);
    }

    private sealed class TestDependencies(Video video, CancellationToken token = default) : IVideoRepository, IVideoStorage
    {
        public List<string> Calls { get; } = [];
        public Error StorageError { get; init; } = Error.None;
        public bool Deleted { get; init; } = true;

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken)
        {
            Assert.Equal(token, cancellationToken);
            Calls.Add("lookup");
            return Task.FromResult(video.Id == videoId && video.OwnerId == ownerId ? video : null);
        }

        public Task<Error> DeleteVideoAsync(Guid videoId, string originalKey, CancellationToken cancellationToken)
        {
            Assert.Equal(token, cancellationToken);
            Assert.Equal(video.Id, videoId);
            Assert.Equal(video.ObjectKey, originalKey);
            Calls.Add("storage");
            return Task.FromResult(StorageError);
        }

        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken)
        {
            Assert.Equal(token, cancellationToken);
            Assert.Equal(video.Id, videoId);
            Assert.Equal(video.OwnerId, ownerId);
            Calls.Add("delete");
            return Task.FromResult(Deleted);
        }

        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task DeleteAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
