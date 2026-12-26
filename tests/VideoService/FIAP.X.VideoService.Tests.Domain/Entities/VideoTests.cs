using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using Xunit;

namespace FIAP.X.VideoService.Tests.Domain.Entities;

public sealed class VideoTests
{
    private readonly Video _video = Video.Create(Guid.NewGuid(), "owner", "test.mp4", "uploads/test.mp4", 42, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(VideoStatus.Completed)]
    [InlineData(VideoStatus.Failed)]
    public void Keeps_the_first_result_on_redelivery_or_late_events(VideoStatus status)
    {
        var result = status == VideoStatus.Completed
            ? new VideoProcessing(status, Guid.NewGuid(), "outputs/test.zip", 5)
            : new VideoProcessing(status, Guid.NewGuid(), FailureReason: "Invalid video");

        Assert.True(_video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid())));
        Assert.True(_video.ApplyProcessingUpdate(result));
        Assert.False(_video.ApplyProcessingUpdate(result));
        Assert.False(_video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid())));
        Assert.False(_video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "other.zip", 2)));
        Assert.False(_video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid(), FailureReason: "Late failure")));
        Assert.Equal(result, _video.Processing);
    }

    [Fact]
    public void Accepts_a_final_result_even_when_the_start_event_was_missed()
    {
        var update = new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "outputs/test.zip", 5);

        Assert.True(_video.ApplyProcessingUpdate(update));
        Assert.Equal(VideoStatus.Completed, _video.Status);
    }
}
