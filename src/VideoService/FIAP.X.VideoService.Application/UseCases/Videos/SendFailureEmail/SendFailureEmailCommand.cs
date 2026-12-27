using FIAP.X.VideoService.Domain.Entities;

namespace FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;

public sealed record SendFailureEmailCommand(Video Video);