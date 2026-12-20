using FIAP.X.Shared.Messaging;
using FIAP.X.VideoService.Domain.Entities;

namespace FIAP.X.VideoService.Application.Messaging;

public static class ProcessVideoMessage
{
    public static VideoMessage<ProcessVideo> Create(Video video)
    {
        return VideoMessage<ProcessVideo>.Create(video.Id, new ProcessVideo(video.ObjectKey, video.UploadedAt));
    }
}
