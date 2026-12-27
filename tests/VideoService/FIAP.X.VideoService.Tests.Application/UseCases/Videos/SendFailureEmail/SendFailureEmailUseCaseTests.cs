using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using Xunit;

namespace FIAP.X.VideoService.Tests.Application.UseCases.Videos.SendFailureEmail;

public sealed class SendFailureEmailUseCaseTests
{
    private readonly TestEmailService _email = new();

    [Theory]
    [InlineData("The source video was not found.", "original não foi encontrado")]
    [InlineData("Could not extract frames from the video.", "extrair as imagens")]
    [InlineData("Internal storage error at uploads/private.mp4", "Ocorreu um erro")]
    public async Task Sends_a_safe_failure_reason_and_identifies_the_video(string reason, string expected)
    {
        using var cancellation = new CancellationTokenSource();
        var video = Video.Create(Guid.NewGuid(), "owner", "aula.mp4", "uploads/private.mp4", 42, DateTimeOffset.UtcNow, "owner@example.com");
        video.ApplyProcessingUpdate(new VideoProcessing(VideoStatus.Failed, Guid.NewGuid(), FailureReason: reason));

        var result = await new SendFailureEmailUseCase(_email).ExecuteAsync(new(video), cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(video.Id, result.Value.VideoId);
        Assert.Equal("owner@example.com", _email.Recipient);
        Assert.Equal(cancellation.Token, _email.Token);
        Assert.Contains("Falha", _email.Subject);
        Assert.Contains(expected, _email.Body);
        Assert.Contains(video.OriginalName, _email.Body);
        Assert.Contains(video.Id.ToString(), _email.Body);
        Assert.DoesNotContain(video.ObjectKey, _email.Body);
    }

    [Theory]
    [InlineData(VideoStatus.Pending, "owner@example.com")]
    [InlineData(VideoStatus.Processing, "owner@example.com")]
    [InlineData(VideoStatus.Completed, "owner@example.com")]
    [InlineData(VideoStatus.Failed, null)]
    public async Task Skips_ineligible_videos(VideoStatus status, string? recipient)
    {
        var video = Video.Create(Guid.NewGuid(), "owner", "test.mp4", "test.mp4", 42, DateTimeOffset.UtcNow, recipient);
        video.ApplyProcessingUpdate(new VideoProcessing(status, Guid.NewGuid()));

        var result = await new SendFailureEmailUseCase(_email).ExecuteAsync(new(video));

        Assert.Equal(ErrorCode.Conflict, result.Error.Code);
        Assert.Null(_email.Recipient);
    }

    private sealed class TestEmailService : IEmailService
    {
        public string? Recipient { get; private set; }
        public CancellationToken Token { get; private set; }
        public string Subject { get; private set; } = string.Empty;
        public string Body { get; private set; } = string.Empty;

        public Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
        {
            Recipient = recipient;
            Token = cancellationToken;
            Subject = subject;
            Body = body;
            return Task.CompletedTask;
        }
    }
}
