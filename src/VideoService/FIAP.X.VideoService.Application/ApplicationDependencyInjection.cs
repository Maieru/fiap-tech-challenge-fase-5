using FIAP.X.VideoService.Application.UseCases.Videos.ApplyVideoEvent;
using FIAP.X.VideoService.Application.UseCases.Videos.DeleteVideo;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideo;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoZip;
using FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;
using FIAP.X.VideoService.Application.UseCases.Videos.SendFailureEmail;
using FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;
using Microsoft.Extensions.DependencyInjection;

namespace FIAP.X.VideoService.Application;

public static class ApplicationDependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IApplyVideoEventUseCase, ApplyVideoEventUseCase>();
        services.AddScoped<IDeleteVideoUseCase, DeleteVideoUseCase>();
        services.AddScoped<IGetVideoUseCase, GetVideoUseCase>();
        services.AddScoped<IGetVideoDetailsUseCase, GetVideoDetailsUseCase>();
        services.AddScoped<IGetVideoZipUseCase, GetVideoZipUseCase>();
        services.AddScoped<IListVideosUseCase, ListVideosUseCase>();
        services.AddScoped<ISendFailureEmailUseCase, SendFailureEmailUseCase>();
        services.AddScoped<IUploadVideoUseCase, UploadVideoUseCase>();
        return services;
    }
}