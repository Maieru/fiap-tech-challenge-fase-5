using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using Xunit;

namespace FIAP.X.VideoService.Tests.Domain.Entities;

public sealed class VideoTests
{
    private readonly Video _video = Video.Create(Guid.NewGuid(), "owner", "test.mp4", "uploads/test.mp4", 42, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    [InlineData("other@example.com, user@example.com")]
    [InlineData("user@example.com\r\nBcc: other@example.com")]
    public void Does_not_notify_without_a_single_valid_recipient(string? email)
    {
        var video = Video.Create(Guid.NewGuid(), "owner", "test.mp4", "test.mp4", 42, DateTimeOffset.UtcNow, email);
        video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid()));
        Assert.Null(video.NotificationEmail);
        Assert.Null(video.FailureEmailRecipient);
    }

    [Fact]
    public void Discards_the_contact_when_a_video_completes()
    {
        var video = Video.Create(Guid.NewGuid(), "owner", "test.mp4", "test.mp4", 42, DateTimeOffset.UtcNow, "user@example.com");
        video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "frames.zip", 4));
        Assert.False(video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid())));
        Assert.Null(video.NotificationEmail);
    }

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

    [Theory]
    [InlineData(VideoStatus.Completed)]
    [InlineData(VideoStatus.Failed)]
    public void Measures_from_the_first_start_to_the_first_terminal_event(VideoStatus status)
    {
        var start = _video.UploadedAt.AddMinutes(2);
        Assert.True(_video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid()) { StartedAt = start }));
        Assert.False(_video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid()) { StartedAt = start.AddSeconds(1) }));
        Assert.True(_video.ApplyProcessingUpdate(new VideoProcessing(status, Guid.NewGuid()) { FinishedAt = start.AddSeconds(5) }));
        Assert.False(_video.ApplyProcessingUpdate(new VideoProcessing(status, Guid.NewGuid()) { FinishedAt = start.AddSeconds(10) }));

        Assert.Equal(TimeSpan.FromSeconds(5), _video.Processing.Duration);
    }

    [Fact]
    public void Does_not_report_a_negative_duration()
    {
        var start = _video.UploadedAt.AddMinutes(2);
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Processing, Guid.NewGuid()) { StartedAt = start });
        _video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid()) { FinishedAt = start.AddSeconds(-1) });

        Assert.Null(_video.Processing.Duration);
    }

    [Fact]
    public void Accepts_a_final_result_even_when_the_start_event_was_missed()
    {
        var update = new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "outputs/test.zip", 5) { FinishedAt = DateTimeOffset.UtcNow };

        Assert.True(_video.ApplyProcessingUpdate(update));
        Assert.Equal(VideoStatus.Completed, _video.Status);
        Assert.Null(_video.Processing.Duration);
    }
}
