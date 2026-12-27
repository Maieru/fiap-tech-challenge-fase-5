using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Infrastructure.Persistence.Mappers;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Persistence.Mappers;

public sealed class VideoMapperTests
{
    [Fact]
    public void Preserves_the_first_processing_result_after_reloading_the_video()
    {
        var video = Video.Create(Guid.NewGuid(), "owner", "test.mp4", "uploads/test.mp4", 42, DateTimeOffset.UtcNow);
        var update = new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "outputs/test.zip", 5)
        {
            StartedAt = video.UploadedAt.AddSeconds(2),
            FinishedAt = video.UploadedAt.AddSeconds(7)
        };
        Assert.True(video.ApplyProcessingUpdate(update));

        var restored = VideoMapper.ToDomain(VideoMapper.ToEntity(video));

        Assert.True(restored.IsSuccess);
        Assert.Equal(update, restored.Value.Processing);
        Assert.False(restored.Value.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid())));
    }

    [Fact]
    public void Preserves_the_uploaded_video_when_mapping_to_the_database_and_back()
    {
        var original = Video.Create(Guid.NewGuid(), "user-42", "sample.mp4", "uploads/object.mp4", 42, DateTimeOffset.UtcNow, "owner@example.com");

        var entity = VideoMapper.ToEntity(original);
        var result = VideoMapper.ToDomain(entity);

        Assert.Equal("Pending", entity.Status);
        Assert.True(result.IsSuccess);
        Assert.Equal(original.Id, result.Value.Id);
        Assert.Equal(original.OwnerId, result.Value.OwnerId);
        Assert.Equal("owner@example.com", result.Value.NotificationEmail);
        Assert.Equal(original.OriginalName, result.Value.OriginalName);
        Assert.Equal(original.ObjectKey, result.Value.ObjectKey);
        Assert.Equal(original.SizeBytes, result.Value.SizeBytes);
        Assert.Equal(original.UploadedAt, result.Value.UploadedAt);
        Assert.Equal(VideoStatus.Pending, result.Value.Status);
    }
}
