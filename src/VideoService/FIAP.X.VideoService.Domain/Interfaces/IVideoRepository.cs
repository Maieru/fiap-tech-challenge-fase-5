using FIAP.X.VideoService.Domain.Entities;

namespace FIAP.X.VideoService.Domain.Interfaces;

public interface IVideoRepository
{
    Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken = default);

    Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken = default);

    Task<bool> DeleteForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken = default);

    // False confirms the transaction was rejected. Uncertain outcomes are exceptions.
    Task<bool> AddAsync(Video video, CancellationToken cancellationToken = default);

    // False means the video does not exist. Repeated events are successful no-ops.
    Task<bool> ApplyProcessingUpdateAsync(Guid videoId, VideoProcessing update, CancellationToken cancellationToken = default);
}