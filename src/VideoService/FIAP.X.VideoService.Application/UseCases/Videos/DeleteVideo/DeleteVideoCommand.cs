namespace FIAP.X.VideoService.Application.UseCases.Videos.DeleteVideo;

public sealed record DeleteVideoCommand(Guid VideoId, string OwnerId);