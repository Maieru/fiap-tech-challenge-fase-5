using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using FIAP.X.VideoService.Application.Abstractions;
using FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;
using FIAP.X.VideoService.Domain.Interfaces;
using FIAP.X.VideoService.Infrastructure.Persistence;
using FIAP.X.VideoService.Infrastructure.Persistence.Repositories;
using FIAP.X.VideoService.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => options.MapInboundClaims = false);
builder.Services.AddAuthorization();

builder.Services.AddDbContext<VideoDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Videos") ??
        throw new InvalidOperationException("Set ConnectionStrings__Videos.")));
builder.Services.AddScoped<IVideoRepository, VideoRepository>();
builder.Services.AddScoped<IUploadVideoUseCase, UploadVideoUseCase>();
builder.Services.AddSingleton<IAmazonS3>(_ =>
{
    var endpoint = builder.Configuration["Storage:ServiceUrl"];
    var region = builder.Configuration["Storage:Region"] ?? "us-east-1";
    var options = string.IsNullOrWhiteSpace(endpoint)
        ? new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(region) }
        : new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = true,
            AuthenticationRegion = region,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };
    return new AmazonS3Client(options);
});
builder.Services.AddScoped<IVideoStorage>(services =>
    new S3VideoStorage(services.GetRequiredService<IAmazonS3>(), builder.Configuration["Storage:Bucket"] ?? "fiap-videos",
        services.GetRequiredService<ILogger<S3VideoStorage>>()));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<VideoDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
await app.RunAsync();