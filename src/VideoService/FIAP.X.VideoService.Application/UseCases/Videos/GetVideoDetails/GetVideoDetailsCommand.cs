namespace FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;

public sealed record GetVideoDetailsCommand(Guid VideoId, string OwnerId);