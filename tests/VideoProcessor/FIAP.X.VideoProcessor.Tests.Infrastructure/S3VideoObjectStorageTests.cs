using Amazon.S3;
using Amazon.S3.Model;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Infrastructure;
using Moq;
using System.Net;
using System.Text;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Infrastructure;

public sealed class S3VideoObjectStorageTests : IDisposable
{
    private const string Bucket = "videos";
    private readonly DirectoryInfo _workspace = Directory.CreateTempSubdirectory("fiap-s3-test-");
    private readonly Mock<IAmazonS3> _client = new(MockBehavior.Strict);

    [Fact]
    public async Task Download_copies_the_object_and_disposes_the_response_stream()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("video content"));
        using var cancellation = new CancellationTokenSource();
        var localPath = Path.Combine(_workspace.FullName, "video");
        _client.Setup(client => client.GetObjectAsync(
                It.Is<GetObjectRequest>(request => request.BucketName == Bucket && request.Key == "uploads/video.mp4"),
                cancellation.Token))
            .ReturnsAsync(new GetObjectResponse { ResponseStream = stream });

        var result = await Storage().DownloadAsync("uploads/video.mp4", localPath, cancellation.Token);

        Assert.Equal(Error.None, result);
        Assert.Equal("video content", await File.ReadAllTextAsync(localPath));
        Assert.False(stream.CanRead);
    }

    [Theory]
    [InlineData("NoSuchKey", HttpStatusCode.NotFound, ErrorCode.NotFound)]
    [InlineData("NoSuchBucket", HttpStatusCode.NotFound, ErrorCode.InternalServerError)]
    [InlineData("ServiceUnavailable", HttpStatusCode.ServiceUnavailable, ErrorCode.InternalServerError)]
    public async Task Download_distinguishes_a_missing_object_from_storage_failures(
        string serviceCode, HttpStatusCode status, ErrorCode expected)
    {
        var localPath = Path.Combine(_workspace.FullName, "video");
        _client.Setup(client => client.GetObjectAsync(It.IsAny<GetObjectRequest>(), CancellationToken.None))
            .ThrowsAsync(new AmazonS3Exception("Test failure") { ErrorCode = serviceCode, StatusCode = status });

        var result = await Storage().DownloadAsync("uploads/video.mp4", localPath, CancellationToken.None);

        Assert.Equal(expected, result.Code);
        Assert.False(File.Exists(localPath));
    }

    [Fact]
    public async Task Upload_sends_the_zip_with_the_requested_object_key()
    {
        const string key = "outputs/video/archive.zip";
        var localPath = Path.Combine(_workspace.FullName, "frames.zip");
        await File.WriteAllTextAsync(localPath, "archive");
        _client.Setup(client => client.PutObjectAsync(It.Is<PutObjectRequest>(request =>
                request.BucketName == Bucket && request.Key == key && request.FilePath == localPath &&
                request.ContentType == "application/zip" && request.UseChunkEncoding == false), CancellationToken.None))
            .ReturnsAsync(new PutObjectResponse());

        _client.Setup(client => client.GetObjectMetadataAsync(It.Is<GetObjectMetadataRequest>(request =>
                request.BucketName == Bucket && request.Key == "uploads/video.mp4"), CancellationToken.None))
            .ReturnsAsync(new GetObjectMetadataResponse());

        var result = await Storage().UploadArchiveAsync("uploads/video.mp4", key, localPath, CancellationToken.None);

        Assert.Equal(Error.None, result);
        _client.VerifyAll();
    }

    [Fact]
    public async Task Upload_returns_a_retryable_error_when_storage_is_unavailable()
    {
        _client.Setup(client => client.PutObjectAsync(It.IsAny<PutObjectRequest>(), CancellationToken.None))
            .ThrowsAsync(new HttpRequestException("Unavailable"));

        var result = await Storage().UploadArchiveAsync("uploads/video.mp4", "outputs/archive.zip", "frames.zip", CancellationToken.None);

        Assert.Equal(ErrorCode.InternalServerError, result.Code);
    }

    [Fact]
    public async Task Removes_a_late_archive_if_the_source_was_deleted_during_processing()
    {
        const string key = "outputs/video/archive.zip";
        _client.Setup(client => client.PutObjectAsync(It.IsAny<PutObjectRequest>(), CancellationToken.None))
            .ReturnsAsync(new PutObjectResponse());
        _client.Setup(client => client.GetObjectMetadataAsync(It.IsAny<GetObjectMetadataRequest>(), CancellationToken.None))
            .ThrowsAsync(new AmazonS3Exception("Missing") { StatusCode = HttpStatusCode.NotFound });
        _client.Setup(client => client.DeleteObjectAsync(It.Is<DeleteObjectRequest>(r => r.BucketName == Bucket && r.Key == key), CancellationToken.None))
            .ReturnsAsync(new DeleteObjectResponse());

        var result = await Storage().UploadArchiveAsync("uploads/video.mp4", key, "frames.zip", CancellationToken.None);

        Assert.Equal(ErrorCode.NotFound, result.Code);
        _client.VerifyAll();
    }

    private S3VideoObjectStorage Storage() => new(_client.Object, Bucket);

    public void Dispose() => _workspace.Delete(recursive: true);
}
