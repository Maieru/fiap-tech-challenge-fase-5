using FIAP.X.VideoService.Domain.Entities;

namespace FIAP.X.VideoService.Domain.Interfaces;

public interface IVideoRepository
{
    // False confirms the transaction was rejected. Uncertain outcomes are exceptions.
    Task<bool> AddAsync(Video video, CancellationToken cancellationToken = default);
}
