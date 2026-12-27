using FIAP.X.Shared.Messaging;
using FIAP.X.VideoService.Application.Messaging;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Interfaces;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;
using FIAP.X.VideoService.Infrastructure.Persistence.Mappers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Text.Json;

namespace FIAP.X.VideoService.Infrastructure.Persistence.Repositories;

public sealed class VideoRepository(VideoDbContext db, ILogger<VideoRepository> logger) : IVideoRepository
{
    public async Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken = default)
    {
        var entities = await db.Videos.AsNoTracking()
            .Where(video => video.OwnerId == ownerId)
            .OrderByDescending(video => video.UploadedAt)
            .ThenByDescending(video => video.Id)
            .ToListAsync(cancellationToken);

        return entities.ConvertAll(MapVideo);
    }

    public async Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken = default)
    {
        var entity = await db.Videos.AsNoTracking()
            .SingleOrDefaultAsync(video => video.Id == videoId && video.OwnerId == ownerId, cancellationToken);

        return entity is null ? null : MapVideo(entity);
    }

    public async Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken = default)
    {
        var entity = await db.Videos.SingleOrDefaultAsync(video => video.Id == videoId && video.OwnerId == ownerId, cancellationToken);
        if (entity is null)
            return false;

        db.Videos.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken = default)
    {
        var entity = await db.Videos.SingleOrDefaultAsync(video => video.Id == videoId, cancellationToken);
        if (entity is null)
            return false;

        var video = MapVideo(entity);
        if (video.ApplyProcessingUpdate(update))
        {
            db.Entry(entity).CurrentValues.SetValues(VideoMapper.ToEntity(video));
            if (video.FailureEmailRecipient is not null)
                entity.NextEmailAttemptAt = DateTimeOffset.UtcNow;

            await db.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    private static Video MapVideo(VideoEntity entity)
    {
        var video = VideoMapper.ToDomain(entity);
        if (!video.IsSuccess)
            throw new InvalidOperationException(video.Error.Description);

        return video.Value;
    }

    public async Task<bool> AddAsync(Video video, CancellationToken cancellationToken = default)
    {
        var message = ProcessVideoMessage.Create(video);
        var videoEntity = VideoMapper.ToEntity(video);
        var outboxEntity = new OutboxMessageEntity
        {
            Id = message.MessageId,
            VideoId = message.VideoId,
            Topic = VideoTopics.Commands,
            Key = message.VideoId.ToString("D"),
            Payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web),
            OccurredAt = message.Data.RequestedAt
        };

        db.Videos.Add(videoEntity);
        db.OutboxMessages.Add(outboxEntity);

        try
        {
            // EF Core saves both inserts in one database transaction.
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException postgres &&
            (postgres.SqlState.StartsWith("22", StringComparison.Ordinal) ||
             postgres.SqlState.StartsWith("23", StringComparison.Ordinal)))
        {
            db.Entry(videoEntity).State = EntityState.Detached;
            db.Entry(outboxEntity).State = EntityState.Detached;
            logger.LogError(error, "PostgreSQL rejected the upload for video {VideoId}.", video.Id);
            return false;
        }
    }
}