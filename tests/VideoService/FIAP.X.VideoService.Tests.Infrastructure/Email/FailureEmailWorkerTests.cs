using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;
using FIAP.X.VideoService.Infrastructure.Email;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Email;

public sealed class FailureEmailWorkerTests
{
    private readonly VideoEntity _row = new()
    {
        Id = Guid.NewGuid(),
        OriginalName = "aula.mp4",
        Status = "Failed",
        NotificationEmail = "owner@example.com",
        NextEmailAttemptAt = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Retries_without_reprocessing_and_removes_the_address_after_acceptance()
    {
        var email = new Mock<IEmailService>(MockBehavior.Strict);
        email.SetupSequence(s => s.SendAsync("owner@example.com", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException())
            .Returns(Task.CompletedTask);
        using var worker = new FailureEmailWorker(Mock.Of<IServiceScopeFactory>(), NullLogger<FailureEmailWorker>.Instance);
        var useCase = new SendFailureEmailUseCase(email.Object);
        var firstAttempt = _row.NextEmailAttemptAt;

        await worker.DeliverAsync(_row, useCase, CancellationToken.None);

        Assert.Equal(1, _row.EmailAttempts);
        Assert.True(_row.NextEmailAttemptAt > firstAttempt);
        Assert.Null(_row.EmailSentAt);
        Assert.Equal("owner@example.com", _row.NotificationEmail);
        Assert.Equal("Failed", _row.Status);

        await worker.DeliverAsync(_row, useCase, CancellationToken.None);

        Assert.Equal(2, _row.EmailAttempts);
        Assert.Null(_row.NextEmailAttemptAt);
        Assert.Null(_row.NotificationEmail);
        Assert.NotNull(_row.EmailSentAt);
        Assert.Equal("Failed", _row.Status);
    }

    [Fact]
    public async Task Stops_after_the_last_attempt_without_marking_delivery()
    {
        var email = new Mock<IEmailService>();
        email.Setup(s => s.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());
        using var worker = new FailureEmailWorker(Mock.Of<IServiceScopeFactory>(), NullLogger<FailureEmailWorker>.Instance);
        _row.EmailAttempts = 6;

        await worker.DeliverAsync(_row, new SendFailureEmailUseCase(email.Object), CancellationToken.None);

        Assert.Equal(7, _row.EmailAttempts);
        Assert.Null(_row.NextEmailAttemptAt);
        Assert.Null(_row.EmailSentAt);
        Assert.Null(_row.NotificationEmail);
    }

    [Fact]
    public async Task Shutdown_does_not_consume_an_attempt()
    {
        var email = new Mock<IEmailService>();
        email.Setup(s => s.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        using var worker = new FailureEmailWorker(Mock.Of<IServiceScopeFactory>(), NullLogger<FailureEmailWorker>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.DeliverAsync(_row, new SendFailureEmailUseCase(email.Object), new CancellationToken(true)));

        Assert.Equal(0, _row.EmailAttempts);
        Assert.NotNull(_row.NextEmailAttemptAt);
        Assert.Null(_row.EmailSentAt);
    }
}
