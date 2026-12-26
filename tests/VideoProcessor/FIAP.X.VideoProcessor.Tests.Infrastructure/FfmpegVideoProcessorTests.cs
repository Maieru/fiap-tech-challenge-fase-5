using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Infrastructure;
using System.IO.Compression;
using Xunit;

namespace FIAP.X.VideoProcessor.Tests.Infrastructure;

public sealed class FfmpegVideoProcessorTests : IDisposable
{
    private static readonly string[] ExpectedFrames = ["frame_0002.png", "frame_0010.png"];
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

    [Fact]
    public async Task Creates_a_zip_with_the_extracted_frames_and_cleans_up()
    {
        var input = Path.Combine(workDirectory.FullName, "input.mp4");
        var output = Path.Combine(workDirectory.FullName, "nested", "frames.zip");
        await File.WriteAllTextAsync(input, "video");
        var processor = new FfmpegVideoProcessor(async (video, workspace, token) =>
        {
            Assert.Equal(input, video);
            await File.WriteAllTextAsync(Path.Combine(workspace, "frame_0010.png"), "ten", token);
            await File.WriteAllTextAsync(Path.Combine(workspace, "frame_0002.png"), "two", token);
            return Error.None;
        });

        var result = await processor.ProcessAsync(input, output, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.FrameCount);
        Assert.Equal(output, result.Value.ArchivePath);
        using var zip = ZipFile.OpenRead(output);
        Assert.Equal(ExpectedFrames, zip.Entries.Select(entry => entry.FullName));
        using var reader = new StreamReader(zip.Entries[0].Open());
        Assert.Equal("two", await reader.ReadToEndAsync());
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(output)!));
    }

    [Fact]
    public async Task Returns_unprocessable_entity_when_extraction_yields_no_frames()
    {
        var input = Path.Combine(workDirectory.FullName, "input.mp4");
        var output = Path.Combine(workDirectory.FullName, "frames.zip");
        await File.WriteAllTextAsync(input, "video");
        var processor = new FfmpegVideoProcessor((_, _, _) => Task.FromResult(Error.None));

        var result = await processor.ProcessAsync(input, output, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.UnprocessableEntity, result.Error.Code);
        Assert.False(File.Exists(output));
        Assert.Empty(workDirectory.GetDirectories());
    }

    [Fact]
    public async Task Preserves_a_zip_created_by_another_writer_during_extraction()
    {
        var input = Path.Combine(workDirectory.FullName, "input.mp4");
        var output = Path.Combine(workDirectory.FullName, "frames.zip");
        await File.WriteAllTextAsync(input, "video");
        var processor = new FfmpegVideoProcessor(async (_, workspace, token) =>
        {
            await File.WriteAllTextAsync(Path.Combine(workspace, "frame_0001.png"), "frame", token);
            await File.WriteAllTextAsync(output, "other archive", token);
            return Error.None;
        });

        var result = await processor.ProcessAsync(input, output, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.Conflict, result.Error.Code);
        Assert.Equal("other archive", await File.ReadAllTextAsync(output));
        Assert.Empty(workDirectory.GetDirectories());
    }

    public void Dispose() => workDirectory.Delete(recursive: true);
}
