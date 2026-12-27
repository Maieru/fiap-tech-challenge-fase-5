using FIAP.X.VideoService.Application;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FIAP.X.VideoService.Infrastructure.Persistence;

public sealed class VideoDbContext(DbContextOptions<VideoDbContext> options) : DbContext(options)
{
    public DbSet<VideoEntity> Videos => Set<VideoEntity>();
    internal DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var videos = modelBuilder.Entity<VideoEntity>();
        videos.ToTable("videos");
        videos.HasKey(video => video.Id);
        videos.Property(video => video.Id).ValueGeneratedNever();
        videos.Property(video => video.OwnerId).HasMaxLength(VideoUploadLimits.MaxOwnerIdLength);
        videos.Property(video => video.NotificationEmail).HasMaxLength(Video.MaxEmailLength);
        videos.HasIndex(video => video.NextEmailAttemptAt).HasFilter("\"NextEmailAttemptAt\" IS NOT NULL");
        videos.Property(video => video.OriginalName).HasMaxLength(VideoUploadLimits.MaxFileNameLength);
        videos.Property(video => video.ObjectKey).HasMaxLength(512);
        videos.Property(video => video.SizeBytes);
        videos.Property(video => video.UploadedAt);
        videos.Property(video => video.Status).HasMaxLength(32).IsConcurrencyToken();
        videos.HasIndex(video => new { video.OwnerId, video.UploadedAt });

        var outbox = modelBuilder.Entity<OutboxMessageEntity>();
        outbox.ToTable("outbox_messages");
        outbox.HasKey(message => message.Id);
        outbox.Property(message => message.Id).ValueGeneratedNever();
        outbox.Property(message => message.Topic).HasMaxLength(255);
        outbox.Property(message => message.Key).HasMaxLength(128);
        outbox.Property(message => message.Payload).HasColumnType("jsonb");
        outbox.HasOne<VideoEntity>().WithMany().HasForeignKey(message => message.VideoId);
        outbox.HasIndex(message => message.OccurredAt).HasFilter("\"PublishedAt\" IS NULL");
    }
}