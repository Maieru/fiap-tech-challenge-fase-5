using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Infrastructure;
using Moq;
using System.Text;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Infrastructure;

public sealed class BlobVideoObjectStorageTests : IDisposable
{
    private const string Source = "uploads/video.mp4";
    private const string Zip = "outputs/video/archive.zip";
    private readonly DirectoryInfo _workspace = Directory.CreateTempSubdirectory("fiap-blob-test-");
    private readonly Mock<BlobClient> _source = new(MockBehavior.Strict);
    private readonly Mock<BlobClient> _archive = new(MockBehavior.Strict);

    [Fact]
    public async Task Download_copies_the_object_and_disposes_the_response_stream()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("video content"));
        using var cancellation = new CancellationTokenSource();
        var localPath = Path.Combine(_workspace.FullName, "video");
        _source.Setup(b => b.DownloadStreamingAsync(It.IsAny<BlobDownloadOptions>(), cancellation.Token))
            .ReturnsAsync(Response.FromValue(BlobsModelFactory.BlobDownloadStreamingResult(stream), Mock.Of<Response>()));

        var result = await Storage().DownloadAsync(Source, localPath, cancellation.Token);

        Assert.Equal(Error.None, result);
        Assert.Equal("video content", await File.ReadAllTextAsync(localPath));
        Assert.False(stream.CanRead);
    }

    [Theory]
    [InlineData("BlobNotFound", 404, ErrorCode.NotFound)]
    [InlineData("ContainerNotFound", 404, ErrorCode.InternalServerError)]
    [InlineData("ServiceUnavailable", 503, ErrorCode.InternalServerError)]
    public async Task Download_distinguishes_a_missing_object_from_storage_failures(string code, int status, ErrorCode expected)
    {
        var localPath = Path.Combine(_workspace.FullName, "video");
        _source.Setup(b => b.DownloadStreamingAsync(It.IsAny<BlobDownloadOptions>(), CancellationToken.None))
            .ThrowsAsync(new RequestFailedException(status, "Test failure", code, null));

        var result = await Storage().DownloadAsync(Source, localPath, CancellationToken.None);

        Assert.Equal(expected, result.Code);
        Assert.False(File.Exists(localPath));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Upload_removes_a_late_archive_only_if_the_source_was_deleted(bool sourceExists)
    {
        var path = Path.Combine(_workspace.FullName, "frames.zip");
        _archive.Setup(b => b.UploadAsync(path, It.Is<BlobUploadOptions>(o => o.HttpHeaders.ContentType == "application/zip"), CancellationToken.None))
            .ReturnsAsync(Response.FromValue(BlobsModelFactory.BlobContentInfo(), Mock.Of<Response>()));
        _source.Setup(b => b.ExistsAsync(CancellationToken.None)).ReturnsAsync(Response.FromValue(sourceExists, Mock.Of<Response>()));
        if (!sourceExists)
            _archive.Setup(b => b.DeleteIfExistsAsync(DeleteSnapshotsOption.None, null, CancellationToken.None))
                .ReturnsAsync(Response.FromValue(true, Mock.Of<Response>()));

        var result = await Storage().UploadArchiveAsync(Source, Zip, path, CancellationToken.None);

        Assert.Equal(sourceExists ? ErrorCode.None : ErrorCode.NotFound, result.Code);
        _archive.VerifyAll();
        _source.VerifyAll();
    }

    [Fact]
    public async Task Upload_returns_a_retryable_error_when_storage_is_unavailable()
    {
        _archive.Setup(b => b.UploadAsync("frames.zip", It.IsAny<BlobUploadOptions>(), CancellationToken.None))
            .ThrowsAsync(new HttpRequestException("Unavailable"));

        var result = await Storage().UploadArchiveAsync(Source, Zip, "frames.zip", CancellationToken.None);

        Assert.Equal(ErrorCode.InternalServerError, result.Code);
    }

    private BlobVideoObjectStorage Storage()
    {
        var container = new Mock<BlobContainerClient>(MockBehavior.Strict);
        container.Setup(c => c.GetBlobClient(Source)).Returns(_source.Object);
        container.Setup(c => c.GetBlobClient(Zip)).Returns(_archive.Object);
        return new BlobVideoObjectStorage(container.Object);
    }

    public void Dispose() => _workspace.Delete(recursive: true);
}
