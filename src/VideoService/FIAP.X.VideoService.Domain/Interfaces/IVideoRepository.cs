using FIAP.X.VideoService.Domain.Entities;

namespace FIAP.X.VideoService.Domain.Interfaces;

public interface IVideoRepository
{
    Task<IReadOnlyList<Video>> ListByOwnerAsync(string ownerId, CancellationToken cancellationToken = default);

    Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken = default);

    // False confirms the transaction was rejected. Uncertain outcomes are exceptions.
    Task<bool> AddAsync(Video video, CancellationToken cancellationToken = default);
}