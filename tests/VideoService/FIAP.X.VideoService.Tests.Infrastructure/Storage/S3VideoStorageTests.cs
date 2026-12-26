using Amazon.S3;
using Amazon.S3.Model;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Net;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Storage;

public sealed class S3VideoStorageTests
{
    private readonly Mock<IAmazonS3> _client = new(MockBehavior.Strict);

    [Theory]
    [InlineData("NoSuchKey", ErrorCode.NotFound)]
    [InlineData("NotFound", ErrorCode.NotFound)]
    [InlineData("NoSuchBucket", ErrorCode.InternalServerError)]
    public async Task OpenRead_distinguishes_missing_files_from_missing_buckets(string code, ErrorCode expected)
    {
        _client.Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), CancellationToken.None))
            .ThrowsAsync(new AmazonS3Exception("Storage details") { ErrorCode = code, StatusCode = HttpStatusCode.NotFound });

        var result = await Storage().OpenReadAsync("frames.zip", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error.Code);
        Assert.DoesNotContain("Storage details", result.Error.Description);
    }

    [Fact]
    public async Task Upload_reports_a_network_failure_without_closing_the_input()
    {
        using var input = new MemoryStream();
        _client.Setup(s => s.PutObjectAsync(It.Is<PutObjectRequest>(r =>
                r.InputStream == input && r.AutoCloseStream == false && r.Key == "film.mp4"), CancellationToken.None))
            .ThrowsAsync(new HttpRequestException("Connection lost"));

        var error = await Storage().UploadAsync("film.mp4", input, CancellationToken.None);

        Assert.Equal(ErrorCode.InternalServerError, error.Code);
        Assert.True(input.CanRead);
    }

    [Fact]
    public async Task Cleanup_failure_does_not_mask_the_original_rejection()
    {
        _client.Setup(s => s.DeleteObjectAsync(It.Is<DeleteObjectRequest>(r =>
                r.BucketName == "videos" && r.Key == "film.mp4"), CancellationToken.None))
            .ThrowsAsync(new IOException("Connection lost"));

        await Storage().DeleteAsync("film.mp4", CancellationToken.None);

        _client.VerifyAll();
    }

    private S3VideoStorage Storage() => new(_client.Object, "videos", NullLogger<S3VideoStorage>.Instance);
}
