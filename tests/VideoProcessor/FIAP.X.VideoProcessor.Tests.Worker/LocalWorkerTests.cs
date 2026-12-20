using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;
using FIAP.X.VideoProcessor.Worker;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using LocalWorker = FIAP.X.VideoProcessor.Worker.Worker;

namespace FIAP.X.VideoProcessor.Tests.Worker;

public sealed class LocalWorkerTests
{
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task Stops_the_host_with_the_exit_code_for_the_processing_result(bool success, int expectedExitCode)
    {
        var job = new LocalVideoJob("source.mp4", "frames.zip");
        var processor = new TestVideoProcessor((input, output, _) =>
        {
            Assert.Equal(job.VideoPath, input);
            Assert.Equal(job.ArchivePath, output);
            return Task.FromResult(success
                ? Result<VideoProcessingResult>.Success(new(output, 2))
                : Result<VideoProcessingResult>.Failure(Error.NotFound("Missing video")));
        });
        using var lifetime = new TestApplicationLifetime();
        using var worker = new LocalWorker(job, processor, lifetime, NullLogger<LocalWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(expectedExitCode, worker.ExitCode);
        Assert.True(lifetime.ApplicationStopping.IsCancellationRequested);
    }
}

internal sealed class TestVideoProcessor(Func<string, string, CancellationToken, Task<Result<VideoProcessingResult>>> execute) : IVideoProcessor
{
    public Task<Result<VideoProcessingResult>> ProcessAsync(string videoPath, string archivePath, CancellationToken cancellationToken) =>
        execute(videoPath, archivePath, cancellationToken);
}

internal sealed class TestApplicationLifetime : IHostApplicationLifetime, IDisposable
{
    private readonly CancellationTokenSource _stopping = new();

    public CancellationToken ApplicationStarted => CancellationToken.None;
    public CancellationToken ApplicationStopping => _stopping.Token;
    public CancellationToken ApplicationStopped => CancellationToken.None;

    public void StopApplication() => _stopping.Cancel();

    public void Dispose() => _stopping.Dispose();
}
