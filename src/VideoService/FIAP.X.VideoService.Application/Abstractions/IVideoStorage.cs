using FIAP.X.Shared.Results;

namespace FIAP.X.VideoService.Application.Abstractions;

public interface IVideoStorage
{
    Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken);
    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
