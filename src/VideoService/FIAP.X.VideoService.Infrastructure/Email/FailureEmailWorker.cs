using FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;
using FIAP.X.VideoService.Infrastructure.Persistence;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;
using FIAP.X.VideoService.Infrastructure.Persistence.Mappers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FIAP.X.VideoService.Infrastructure.Email;

internal sealed class FailureEmailWorker(IServiceScopeFactory scopes, ILogger<FailureEmailWorker> logger) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(10), TimeSpan.FromHours(1), TimeSpan.FromHours(6)
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await SendNextAsync(stoppingToken))
                    continue;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Could not process the next failure email. Retrying.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> SendNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VideoDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Keep other replicas from sending this notification while the provider confirms it.
        var rows = await db.Videos.FromSqlRaw("""
            SELECT * FROM videos
            WHERE "NextEmailAttemptAt" <= now() AND "EmailSentAt" IS NULL AND "Status" = 'Failed'
            ORDER BY "NextEmailAttemptAt", "Id"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return false;

        var useCase = scope.ServiceProvider.GetRequiredService<ISendFailureEmailUseCase>();
        await DeliverAsync(rows[0], useCase, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    internal async Task DeliverAsync(VideoEntity row, ISendFailureEmailUseCase useCase, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var video = VideoMapper.ToDomain(row);
            if (!video.IsSuccess)
                throw new InvalidOperationException(video.Error.Description);

            var result = await useCase.ExecuteAsync(new SendFailureEmailCommand(video.Value), timeout.Token);
            if (result.IsSuccess)
            {
                row.EmailSentAt = DateTimeOffset.UtcNow;
                if (logger.IsEnabled(LogLevel.Information))
                    logger.LogInformation("Provider accepted the failure email for video {VideoId}.", row.Id);
            }
            else
            {
                logger.LogWarning("Skipping ineligible failure email for video {VideoId}.", row.Id);
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            // Provider exceptions can contain recipient addresses.
            if (row.EmailAttempts < RetryDelays.Length)
            {
                row.NextEmailAttemptAt = DateTimeOffset.UtcNow + RetryDelays[row.EmailAttempts];
                row.EmailAttempts++;
                logger.LogWarning("Email attempt {Attempt} for video {VideoId} failed ({ErrorType}). Retrying at {NextAttempt}.",
                    row.EmailAttempts, row.Id, error.GetType().Name, row.NextEmailAttemptAt);
                return;
            }

            logger.LogError("Failure email retries exhausted for video {VideoId} ({ErrorType}).", row.Id, error.GetType().Name);
        }

        row.EmailAttempts++;
        row.NextEmailAttemptAt = null;
        row.NotificationEmail = null;
    }
}