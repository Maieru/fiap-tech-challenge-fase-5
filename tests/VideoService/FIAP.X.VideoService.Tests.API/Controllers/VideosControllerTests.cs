using Amazon.S3;
using Amazon.S3.Model;
using FIAP.X.VideoService.API.Controllers;
using FIAP.X.VideoService.Application.UseCases.Videos.GetVideoDetails;
using FIAP.X.VideoService.Application.UseCases.Videos.ListVideos;
using FIAP.X.VideoService.Application.UseCases.Videos.UploadVideo;
using FIAP.X.VideoService.Domain.Entities;
using FIAP.X.VideoService.Domain.Enums;
using FIAP.X.VideoService.Domain.Interfaces;
using FIAP.X.VideoService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Moq;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Xunit;

namespace FIAP.X.VideoService.Tests.API.Controllers;

public sealed class VideosControllerTests : IDisposable
{
    private readonly SymmetricSecurityKey _key = new(RandomNumberGenerator.GetBytes(32));
    private readonly Mock<IAmazonS3> _storage = new(MockBehavior.Strict);
    private readonly WebApplicationFactory<VideosController> _factory;

    public VideosControllerTests()
    {
        var database = Guid.NewGuid().ToString();
        _factory = new WebApplicationFactory<VideosController>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Database:MigrateOnStartup", "false");
            builder.UseSetting("Kafka:BootstrapServers", "");
            builder.UseSetting("Email:Provider", "");
            builder.UseSetting("Email:From", "");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<VideoDbContext>>();
                services.AddDbContext<VideoDbContext>(options => options.UseInMemoryDatabase(database));
                services.AddSingleton(_storage.Object);
                services.Configure<JwtBearerOptions>("Bearer", options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidAudience = "videos",
                        ValidIssuer = "tests",
                        IssuerSigningKey = _key
                    };
                });
            });
        });
    }

    [Fact]
    public async Task Rejects_anonymous_requests_and_tokens_with_an_empty_subject()
    {
        using var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/videos")).StatusCode);
        Authenticate(client, "");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/videos")).StatusCode);
    }

    [Fact]
    public async Task OpenApi_describes_bearer_authentication()
    {
        using var client = _factory.CreateClient();
        var document = await client.GetStringAsync("/openapi/v1.json");
        Assert.Contains("bearer", document, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/videos/{videoId}/download", document);
        Assert.Contains("/videos/{videoId}/details", document);
    }

    [Fact]
    public async Task Details_returns_only_public_metadata_to_the_owner_without_reading_storage()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();
        var path = $"/videos/{id}/details";
        await using var scope = _factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IVideoRepository>();
        var start = DateTimeOffset.UtcNow;
        await repository.AddAsync(Video.Create(id, "owner", "film.mp4", "uploads/private.mp4", 123, start.AddMinutes(-1)));
        await repository.ApplyProcessingUpdateAsync(id, new VideoProcessing(VideoStatus.Processing, Guid.NewGuid()) { StartedAt = start });
        await repository.ApplyProcessingUpdateAsync(id, new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "outputs/private.zip", 8)
        {
            FinishedAt = start.AddSeconds(2.5)
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        Authenticate(client, "other");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Authenticate(client, "owner");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/videos/{Guid.Empty}/details")).StatusCode);
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var details = await response.Content.ReadFromJsonAsync<GetVideoDetailsResponse>();
        Assert.NotNull(details);
        Assert.Equal(id, details.VideoId);
        Assert.Equal(8, details.FrameCount);
        Assert.Equal(2.5, details.ProcessingDurationSeconds);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private", json);
        Assert.DoesNotContain("ownerId", json);
        _storage.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Rejects_uploads_without_the_video_field()
    {
        using var client = _factory.CreateClient();
        Authenticate(client, "owner");
        using var form = new MultipartFormDataContent { { new StringContent("video"), "wrong", "film.mp4" } };
        using var response = await client.PostAsync("/videos", form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Queues_only_the_first_failure_for_the_token_email_and_never_exposes_it()
    {
        using var client = _factory.CreateClient();
        Authenticate(client, "owner", "owner@example.com");
        _storage.Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PutObjectResponse());
        using var form = new MultipartFormDataContent
        {
            { new StringContent("video"), "video", "film.mp4" },
            { new StringContent("other@example.com"), "email" }
        };
        using var accepted = await client.PostAsync("/videos", form);
        var upload = await accepted.Content.ReadFromJsonAsync<UploadVideoResponse>();
        Assert.NotNull(upload);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VideoDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IVideoRepository>();
        var row = await db.Videos.SingleAsync();
        Assert.Equal("owner@example.com", row.NotificationEmail);
        Assert.Null(row.NextEmailAttemptAt);
        var failure = new VideoProcessing(VideoStatus.Failed, Guid.NewGuid(), FailureReason: "Invalid video");
        Assert.True(await repository.ApplyProcessingUpdateAsync(upload.VideoId, failure));
        Assert.NotNull(row.NextEmailAttemptAt);
        Assert.DoesNotContain("owner@example.com", await client.GetStringAsync($"/videos/{upload.VideoId}/details"));
        Assert.DoesNotContain("owner@example.com", await client.GetStringAsync("/videos"));

        row.EmailAttempts = 1;
        row.NextEmailAttemptAt = DateTimeOffset.UtcNow.AddMinutes(5);
        var scheduled = row.NextEmailAttemptAt;
        await db.SaveChangesAsync();
        Assert.True(await repository.ApplyProcessingUpdateAsync(upload.VideoId, failure));
        Assert.True(await repository.ApplyProcessingUpdateAsync(upload.VideoId, failure with { MessageId = Guid.NewGuid() }));
        Assert.Equal(scheduled, row.NextEmailAttemptAt);
        Assert.Equal(1, row.EmailAttempts);
    }

    [Fact]
    public async Task Only_the_owner_can_list_and_download_the_original_and_completed_archive()
    {
        using var client = _factory.CreateClient();
        Authenticate(client, "owner");
        _storage.Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PutObjectResponse());
        using var form = new MultipartFormDataContent { { new StringContent("video"), "video", "film.mp4" } };
        using var accepted = await client.PostAsync("/videos", form);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var upload = await accepted.Content.ReadFromJsonAsync<UploadVideoResponse>();
        Assert.NotNull(upload);
        var id = upload.VideoId;
        var path = $"/videos/{id}";
        var list = await client.GetFromJsonAsync<ListVideosResponse>("/videos");
        Assert.Equal(id, Assert.Single(list!.Videos).VideoId);
        Assert.Equal(HttpStatusCode.Conflict, (await client.GetAsync(path + "/download")).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IVideoRepository>();
        var update = new VideoProcessing(VideoStatus.Completed, Guid.NewGuid(), "frames.zip", 1);
        Assert.True(await repository.ApplyProcessingUpdateAsync(id, update));

        Authenticate(client, "another-user");
        Assert.Empty((await client.GetFromJsonAsync<ListVideosResponse>("/videos"))!.Videos);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "/download")).StatusCode);

        Authenticate(client, "owner");
        SetupDownload($"uploads/{id}.mp4", "original");
        SetupDownload("frames.zip", "archive");
        Assert.Equal("original", await client.GetStringAsync(path));
        using var download = await client.GetAsync(path + "/download");
        Assert.Equal("application/zip", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("film.zip", download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("archive", await download.Content.ReadAsStringAsync());
        _storage.VerifyAll();
    }

    [Fact]
    public async Task Only_the_owner_can_delete_a_video_and_its_files()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();
        var key = $"uploads/{id}.mp4";
        var path = $"/videos/{id}";
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IVideoRepository>();
            await repository.AddAsync(Video.Create(id, "owner", "film.mp4", key, 5, DateTimeOffset.UtcNow));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync(path)).StatusCode);
        Authenticate(client, "other");
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(path)).StatusCode);
        _storage.VerifyNoOtherCalls();

        Authenticate(client, "owner");
        _storage.Setup(s => s.DeleteObjectAsync(It.Is<DeleteObjectRequest>(r => r.Key == key), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse());
        _storage.Setup(s => s.ListObjectsV2Async(It.Is<ListObjectsV2Request>(r => r.Prefix == $"outputs/{id}/"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(path)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<ListVideosResponse>("/videos"))!.Videos);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(path)).StatusCode);
        _storage.VerifyAll();
    }

    private void SetupDownload(string key, string content)
    {
        _storage.Setup(s => s.GetObjectAsync(It.Is<GetObjectRequest>(r => r.Key == key), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new GetObjectResponse { ResponseStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content)) });
    }

    private void Authenticate(HttpClient client, string subject, string? email = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = subject };
        if (email is not null)
            claims["email"] = email;

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "tests",
            Audience = "videos",
            Claims = claims,
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256)
        });
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
    }

    public void Dispose() => _factory.Dispose();
}
