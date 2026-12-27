using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace FIAP.X.VideoService.Tests.Infrastructure.Storage;

public sealed class BlobVideoStorageTests
{
    private readonly Mock<BlobContainerClient> _container = new(MockBehavior.Strict);

    [Theory]
    [InlineData("BlobNotFound", ErrorCode.NotFound)]
    [InlineData("ContainerNotFound", ErrorCode.InternalServerError)]
    [InlineData("AuthorizationFailure", ErrorCode.InternalServerError)]
    public async Task OpenRead_distinguishes_missing_files_from_storage_failures(string code, ErrorCode expected)
    {
        Blob("frames.zip").Setup(b => b.DownloadStreamingAsync(It.IsAny<BlobDownloadOptions>(), CancellationToken.None))
            .ThrowsAsync(new RequestFailedException(404, "Storage details", code, null));

        var result = await Storage().OpenReadAsync("frames.zip", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error.Code);
        Assert.DoesNotContain("Storage details", result.Error.Description);
    }

    [Fact]
    public async Task Upload_reports_a_network_failure_without_closing_the_input()
    {
        using var input = new MemoryStream();
        Blob("film.mp4").Setup(b => b.UploadAsync(input, CancellationToken.None)).ThrowsAsync(new HttpRequestException());

        var error = await Storage().UploadAsync("film.mp4", input, CancellationToken.None);

        Assert.Equal(ErrorCode.InternalServerError, error.Code);
        Assert.True(input.CanRead);
    }

    [Fact]
    public async Task Cleanup_failure_does_not_mask_the_original_rejection()
    {
        var blob = Blob("film.mp4");
        blob.Setup(b => b.DeleteAsync(DeleteSnapshotsOption.IncludeSnapshots, null, CancellationToken.None))
            .ThrowsAsync(new IOException("Connection lost"));

        await Storage().DeleteAsync("film.mp4", CancellationToken.None);

        blob.VerifyAll();
    }

    [Fact]
    public async Task Delete_removes_the_original_and_every_page_of_outputs_for_the_video()
    {
        using var source = new CancellationTokenSource();
        var id = Guid.NewGuid();
        var prefix = $"outputs/{id}/";
        var keys = new List<string>();
        foreach (var key in new[] { "film.mp4", prefix + "one.zip", prefix + "two.zip" })
        {
            Blob(key).Setup(b => b.DeleteAsync(DeleteSnapshotsOption.IncludeSnapshots, null, source.Token))
                .Callback(() => keys.Add(key)).ReturnsAsync(Mock.Of<Response>());
        }

        var pages = AsyncPageable<BlobItem>.FromPages([
            Page<BlobItem>.FromValues([BlobsModelFactory.BlobItem(name: prefix + "one.zip")], "next", Mock.Of<Response>()),
            Page<BlobItem>.FromValues([BlobsModelFactory.BlobItem(name: prefix + "two.zip")], null, Mock.Of<Response>())
        ]);
        _container.Setup(c => c.GetBlobsAsync(It.Is<GetBlobsOptions>(o => o.Prefix == prefix), source.Token)).Returns(pages);

        Assert.Equal(Error.None, await Storage().DeleteVideoAsync(id, "film.mp4", source.Token));
        Assert.Equal(["film.mp4", prefix + "one.zip", prefix + "two.zip"], keys);
        _container.VerifyAll();
    }

    [Fact]
    public async Task Delete_can_retry_after_a_partial_failure_without_hiding_a_missing_container()
    {
        var id = Guid.NewGuid();
        Blob("film.mp4").Setup(b => b.DeleteAsync(DeleteSnapshotsOption.IncludeSnapshots, null, CancellationToken.None))
            .ThrowsAsync(new RequestFailedException(404, "Already deleted", "BlobNotFound", null));
        _container.SetupSequence(c => c.GetBlobsAsync(It.IsAny<GetBlobsOptions>(), CancellationToken.None))
            .Throws(new RequestFailedException(404, "Storage details", "ContainerNotFound", null))
            .Returns(AsyncPageable<BlobItem>.FromPages([]));

        var error = await Storage().DeleteVideoAsync(id, "film.mp4", CancellationToken.None);

        Assert.Equal(ErrorCode.InternalServerError, error.Code);
        Assert.DoesNotContain("Storage details", error.Description);
        Assert.Equal(Error.None, await Storage().DeleteVideoAsync(id, "film.mp4", CancellationToken.None));
    }

    private Mock<BlobClient> Blob(string key)
    {
        var blob = new Mock<BlobClient>(MockBehavior.Strict);
        _container.Setup(c => c.GetBlobClient(key)).Returns(blob.Object);
        return blob;
    }

    private BlobVideoStorage Storage() => new(_container.Object, NullLogger<BlobVideoStorage>.Instance);
}
