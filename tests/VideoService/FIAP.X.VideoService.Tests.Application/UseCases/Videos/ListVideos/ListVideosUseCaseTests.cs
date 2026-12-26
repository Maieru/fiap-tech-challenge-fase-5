using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Interfaces;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.ListVideos;

public sealed class ListVideosUseCaseTests
{
    [Fact]
    public async Task Lists_the_owners_video_metadata_in_repository_order()
    {
        var now = DateTimeOffset.UtcNow;
        var recent = Video.Create(Guid.NewGuid(), "owner", "new.mp4", "uploads/new.mp4", 42, now);
        var older = Video.Create(Guid.NewGuid(), "owner", "old.mp4", "uploads/old.mp4", 21, now.AddDays(-1));
        var other = Video.Create(Guid.NewGuid(), "other", "other.mp4", "uploads/other.mp4", 9, now);
        var repository = new TestRepository([recent, other, older]);
        using var cancellation = new CancellationTokenSource();

        var result = await new ListVideosUseCase(repository).ExecuteAsync(new ListVideosCommand { OwnerId = "owner" }, cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(cancellation.Token, repository.ReceivedToken);
        Assert.Collection(result.Value.Videos, first =>
        {
            Assert.Equal(recent.Id, first.VideoId);
            Assert.Equal(recent.OriginalName, first.OriginalName);
            Assert.Equal(recent.SizeBytes, first.SizeBytes);
            Assert.Equal(recent.UploadedAt, first.UploadedAt);
            Assert.Equal("Pending", first.Status);
        }, second => Assert.Equal(older.Id, second.VideoId));
    }

    [Fact]
    public async Task Returns_an_empty_list_when_the_owner_has_no_videos()
    {
        var repository = new TestRepository([]);

        var result = await new ListVideosUseCase(repository).ExecuteAsync(new ListVideosCommand { OwnerId = "owner" });

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Videos);
    }

    [Theory]
    [InlineData('x', 0)]
    [InlineData(' ', 1)]
    [InlineData('x', VideoUploadLimits.MaxOwnerIdLength + 1)]
    public async Task Rejects_an_invalid_owner_before_querying_the_repository(char character, int length)
    {
        var repository = new TestRepository([]);
        var command = new ListVideosCommand { OwnerId = new string(character, length) };

        var result = await new ListVideosUseCase(repository).ExecuteAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.Unauthorized, result.Error.Code);
        Assert.Null(repository.ReceivedToken);
    }

    private sealed class TestRepository(IReadOnlyList<Video> videos) : IVideoRepository
    {
        public Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public CancellationToken? ReceivedToken { get; private set; }

        public Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken)
        {
            ReceivedToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<Video>>(videos.Where(video => video.OwnerId == ownerId).ToArray());
        }

        public Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> AddAsync(Video video, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
