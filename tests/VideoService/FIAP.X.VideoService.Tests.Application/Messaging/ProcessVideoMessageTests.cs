using FIAP.X.Shared.Messaging;
using FIAP.X.VideoService.Application.Messaging;
using FIAP.X.VideoService.Domain.Entities;
using System.Text.Json;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.Messaging;

public sealed class ProcessVideoMessageTests
{
    [Fact]
    public void Creates_the_processing_command_from_the_uploaded_video()
    {
        var video = Video.Create(Guid.NewGuid(), "user-42", "video.mp4", "uploads/video.mp4", 5, DateTimeOffset.UtcNow, "owner@example.com");

        var message = ProcessVideoMessage.Create(video);

        Assert.Equal(video.Id, message.VideoId);
        Assert.Equal(nameof(ProcessVideo), message.Type);
        Assert.NotEqual(Guid.Empty, message.MessageId);
        Assert.Equal(new ProcessVideo(video.ObjectKey, video.UploadedAt), message.Data);
        Assert.DoesNotContain("owner@example.com", JsonSerializer.Serialize(message));
    }
}
