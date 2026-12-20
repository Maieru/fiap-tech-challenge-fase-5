using System.Text.Json;
using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Application;

public sealed class VideoCommandReaderTests
{
    [Fact]
    public void Reads_the_shared_kafka_envelope()
    {
        var expected = VideoMessage<ProcessVideo>.Create(Guid.NewGuid(), new("uploads/video.mp4", DateTimeOffset.UtcNow));
        var json = JsonSerializer.Serialize(expected, JsonSerializerOptions.Web);
        var result = VideoCommandReader.Read(expected.VideoId.ToString("D"), json);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
    }

    [Fact]
    public void Rejects_a_valid_command_with_a_key_for_another_video()
    {
        var command = VideoMessage<ProcessVideo>.Create(Guid.NewGuid(), new("uploads/video.mp4", DateTimeOffset.UtcNow));
        var result = VideoCommandReader.Read(Guid.NewGuid().ToString("D"),
            JsonSerializer.Serialize(command, JsonSerializerOptions.Web));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.BadRequest, result.Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    [InlineData("{}")]
    public void Rejects_missing_or_malformed_envelopes(string? json)
    {
        var result = VideoCommandReader.Read(Guid.NewGuid().ToString("D"), json);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.BadRequest, result.Error.Code);
    }
}
