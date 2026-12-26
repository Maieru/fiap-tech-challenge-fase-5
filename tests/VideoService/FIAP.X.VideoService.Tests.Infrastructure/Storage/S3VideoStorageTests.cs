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

    [Fact]
    public async Task Delete_removes_the_original_and_every_page_of_outputs_for_the_video()
    {
        using var source = new CancellationTokenSource();
        var id = Guid.NewGuid();
        var prefix = $"outputs/{id}/";
        var keys = new List<string>();
        _client.Setup(s => s.DeleteObjectAsync(It.Is<DeleteObjectRequest>(r => r.BucketName == "videos"), source.Token))
            .Callback<DeleteObjectRequest, CancellationToken>((request, _) => keys.Add(request.Key))
            .ReturnsAsync(new DeleteObjectResponse());
        _client.Setup(s => s.ListObjectsV2Async(It.Is<ListObjectsV2Request>(r =>
                r.BucketName == "videos" && r.Prefix == prefix && r.ContinuationToken == null), source.Token))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = [new() { Key = prefix + "one.zip" }], NextContinuationToken = "next" });
        _client.Setup(s => s.ListObjectsV2Async(It.Is<ListObjectsV2Request>(r =>
                r.BucketName == "videos" && r.Prefix == prefix && r.ContinuationToken == "next"), source.Token))
            .ReturnsAsync(new ListObjectsV2Response { S3Objects = [new() { Key = prefix + "two.zip" }] });

        var result = await Storage().DeleteVideoAsync(id, "film.mp4", source.Token);

        Assert.Equal(Error.None, result);
        Assert.Equal(["film.mp4", prefix + "one.zip", prefix + "two.zip"], keys);
        _client.VerifyAll();
    }

    [Fact]
    public async Task Delete_can_retry_after_a_partial_failure_without_hiding_a_missing_bucket()
    {
        var id = Guid.NewGuid();
        _client.Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), CancellationToken.None))
            .ThrowsAsync(new AmazonS3Exception("Already deleted") { ErrorCode = "NoSuchKey" });
        _client.SetupSequence(s => s.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), CancellationToken.None))
            .ThrowsAsync(new AmazonS3Exception("Storage details") { ErrorCode = "NoSuchBucket" })
            .ReturnsAsync(new ListObjectsV2Response());

        var error = await Storage().DeleteVideoAsync(id, "film.mp4", CancellationToken.None);

        Assert.Equal(ErrorCode.InternalServerError, error.Code);
        Assert.DoesNotContain("Storage details", error.Description);
        Assert.Equal(Error.None, await Storage().DeleteVideoAsync(id, "film.mp4", CancellationToken.None));
    }

    private S3VideoStorage Storage() => new(_client.Object, "videos", NullLogger<S3VideoStorage>.Instance);
}
