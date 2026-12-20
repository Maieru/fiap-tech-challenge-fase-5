using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Infrastructure;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Infrastructure;

public sealed class FfmpegVideoProcessorTests : IDisposable
{
    private readonly DirectoryInfo workDirectory = Directory.CreateTempSubdirectory("fiap-x-tests-");

    [Fact]
    public async Task ProcessAsync_preserves_an_existing_archive()
    {
        var input = Path.Combine(workDirectory.FullName, "input.mp4");
        var output = Path.Combine(workDirectory.FullName, "existing.zip");
        await File.WriteAllTextAsync(input, "unused input");
        await File.WriteAllTextAsync(output, "original archive");

        var result = await CreateProcessor().ProcessAsync(input, output, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.Conflict, result.Error.Code);
        Assert.Equal("original archive", await File.ReadAllTextAsync(output));
        Assert.Empty(workDirectory.GetDirectories());
    }

    [Fact]
    public async Task ProcessAsync_cleans_up_when_FFmpeg_cannot_start()
    {
        var input = Path.Combine(workDirectory.FullName, "input.mp4");
        var output = Path.Combine(workDirectory.FullName, "output.zip");
        await File.WriteAllTextAsync(input, "unused input");

        var result = await CreateProcessor().ProcessAsync(input, output, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.InternalServerError, result.Error.Code);
        Assert.False(File.Exists(output));
        Assert.Empty(workDirectory.GetDirectories());
    }

    [Fact]
    public async Task ProcessAsync_returns_not_found_for_a_missing_input()
    {
        var input = Path.Combine(workDirectory.FullName, "missing.mp4");
        var output = Path.Combine(workDirectory.FullName, "output.zip");

        var result = await CreateProcessor().ProcessAsync(input, output, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.NotFound, result.Error.Code);
        Assert.False(File.Exists(output));
    }

    private FfmpegVideoProcessor CreateProcessor() =>
        new(Path.Combine(workDirectory.FullName, "missing-ffmpeg"));

    public void Dispose() => workDirectory.Delete(recursive: true);
}
