namespace FIAP.X.VideoService.Infrastructure.Persistence.Entities;

internal sealed class OutboxMessageEntity
{
    public Guid Id { get; init; }
    public Guid VideoId { get; init; }
    public required string Topic { get; init; }
    public required string Key { get; init; }
    public required string Payload { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset? PublishedAt { get; set; }
}
