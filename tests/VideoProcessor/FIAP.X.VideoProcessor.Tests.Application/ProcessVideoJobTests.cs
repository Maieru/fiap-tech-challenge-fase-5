using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Application;

public sealed class ProcessVideoJobTests
{
    [Fact]
    public async Task Successful_job_uploads_the_archive_and_removes_the_workspace()
    {
        var command = VideoMessage<ProcessVideo>.Create(Guid.NewGuid(), new("uploads/video.mp4", DateTimeOffset.UtcNow));
        var storage = new TestStorage();
        var processor = new TestProcessor();

        var result = await new ProcessVideoJob(storage, processor).ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.FrameCount);
        Assert.Equal(command.Data.VideoPath, storage.DownloadedKey);
        Assert.Equal(result.Value.ZipPath, storage.UploadedKey);
        Assert.StartsWith($"outputs/{command.VideoId:D}/{command.MessageId:D}/", storage.UploadedKey);
        Assert.False(Directory.Exists(Path.GetDirectoryName(storage.LocalVideo)));
    }

    [Fact]
    public async Task Invalid_video_never_uploads_an_archive()
    {
        var command = VideoMessage<ProcessVideo>.Create(Guid.NewGuid(), new("uploads/bad.mp4", DateTimeOffset.UtcNow));
        var storage = new TestStorage();
        var processor = new TestProcessor(Error.UnprocessableEntity("Invalid video"));

        var result = await new ProcessVideoJob(storage, processor).ExecuteAsync(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.UnprocessableEntity, result.Error.Code);
        Assert.Null(storage.UploadedKey);
        Assert.False(Directory.Exists(Path.GetDirectoryName(storage.LocalVideo)));
    }

    private sealed class TestStorage : IVideoObjectStorage
    {
        public string? DownloadedKey { get; private set; }
        public string? UploadedKey { get; private set; }
        public string? LocalVideo { get; private set; }

        public async Task<Error> DownloadAsync(string key, string localPath, CancellationToken cancellationToken)
        {
            DownloadedKey = key;
            LocalVideo = localPath;
            await File.WriteAllTextAsync(localPath, "sample video", cancellationToken);
            return Error.None;
        }

        public async Task<Error> UploadArchiveAsync(string sourceKey, string key, string localPath, CancellationToken cancellationToken)
        {
            Assert.Equal(DownloadedKey, sourceKey);
            Assert.Equal("sample archive", await File.ReadAllTextAsync(localPath, cancellationToken));
            UploadedKey = key;
            return Error.None;
        }
    }

    private sealed class TestProcessor(Error? error = null) : IVideoProcessor
    {
        public async Task<Result<VideoProcessingResult>> ProcessAsync(
            string videoPath, string archivePath, CancellationToken cancellationToken)
        {
            Assert.Equal("sample video", await File.ReadAllTextAsync(videoPath, cancellationToken));
            if (error is not null)
                return Result<VideoProcessingResult>.Failure(error);

            await File.WriteAllTextAsync(archivePath, "sample archive", cancellationToken);
            return Result<VideoProcessingResult>.Success(new(archivePath, 3));
        }
    }
}
