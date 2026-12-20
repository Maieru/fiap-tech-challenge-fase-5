using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;

namespace FIAP.X.VideoProcessor.Infrastructure;

public sealed class FfmpegVideoProcessor : IVideoProcessor
{
    private readonly Func<string, string, CancellationToken, Task<Error>> _extractFrames;

    public FfmpegVideoProcessor(string ffmpegPath)
        : this((video, workspace, token) => ExtractFramesAsync(ffmpegPath, video, workspace, token))
    {
    }

    internal FfmpegVideoProcessor(Func<string, string, CancellationToken, Task<Error>> extractFrames)
    {
        _extractFrames = extractFrames;
    }

    public async Task<Result<VideoProcessingResult>> ProcessAsync(string videoPath, string archivePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string input;
        string output;

        try
        {
            input = Path.GetFullPath(videoPath);
            output = Path.GetFullPath(archivePath);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Result<VideoProcessingResult>.Failure(Error.BadRequest(error.Message));
        }

        if (!File.Exists(input))
            return Result<VideoProcessingResult>.Failure(Error.NotFound($"The input video was not found: '{input}'."));

        if (!string.Equals(Path.GetExtension(output), ".zip", StringComparison.OrdinalIgnoreCase))
            return Result<VideoProcessingResult>.Failure(Error.BadRequest("The output file must have a .zip extension."));

        if (File.Exists(output) || Directory.Exists(output))
            return Result<VideoProcessingResult>.Failure(Error.Conflict($"The output path already exists: '{output}'."));

        var outputDirectory = Path.GetDirectoryName(output)!;
        var workDirectory = Path.Combine(outputDirectory, $".fiap-x-{Guid.NewGuid():N}");

        try
        {
            _ = Directory.CreateDirectory(workDirectory);
            var extractionError = await _extractFrames(input, workDirectory, cancellationToken);
            if (extractionError.Code != ErrorCode.None)
                return Result<VideoProcessingResult>.Failure(extractionError);

            var frames = Directory.GetFiles(workDirectory, "frame_*.png")
                .OrderBy(path => path.Length)
                .ThenBy(path => path, StringComparer.Ordinal)
                .ToArray();

            if (frames.Length == 0)
                return Result<VideoProcessingResult>.Failure(
                    Error.UnprocessableEntity("FFmpeg did not extract any frames from the video."));

            var stagedArchive = Path.Combine(workDirectory, "frames.zip");
            await CreateArchiveAsync(frames, stagedArchive, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(stagedArchive, output);
            }
            catch (IOException) when (File.Exists(output) || Directory.Exists(output))
            {
                return Result<VideoProcessingResult>.Failure(Error.Conflict($"The output path already exists: '{output}'."));
            }

            return Result<VideoProcessingResult>.Success(new VideoProcessingResult(output, frames.Length));
        }
        catch (Win32Exception error)
        {
            return Result<VideoProcessingResult>.Failure(
                Error.InternalServerError($"Could not run FFmpeg. Check PATH or FFMPEG_PATH. {error.Message}"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Result<VideoProcessingResult>.Failure(
                Error.InternalServerError($"Could not access the video or write the archive. {error.Message}"));
        }
        finally
        {
            try
            {
                if (Directory.Exists(workDirectory))
                    Directory.Delete(workDirectory, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning("Could not clean temporary directory '{0}': {1}", workDirectory, error.Message);
            }
        }
    }

    private static async Task<Error> ExtractFramesAsync(string ffmpegPath, string videoPath, string workDirectory, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        string[] arguments =
        [
            "-hide_banner", "-nostdin", "-loglevel", "error", "-xerror",
            "-i", videoPath, "-map", "0:V:0", "-vf", "fps=1",
            Path.Combine(workDirectory, "frame_%04d.png")
        ];

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start FFmpeg.");

        // Drain stderr while FFmpeg exits, including when cancellation stops the process.
        var readErrors = process.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                    // FFmpeg may exit between the status check and the kill request.
                }
            }

            await process.WaitForExitAsync(CancellationToken.None);
            _ = await readErrors;
            throw;
        }

        var errors = (await readErrors).Trim();

        return process.ExitCode == 0
            ? Error.None
            : Error.UnprocessableEntity($"FFmpeg exited with code {process.ExitCode}. {errors}");
    }

    private static async Task CreateArchiveAsync(IEnumerable<string> frames, string archivePath, CancellationToken cancellationToken)
    {
        using var archiveFile = File.Open(archivePath, FileMode.CreateNew, FileAccess.Write);
        using var archive = new ZipArchive(archiveFile, ZipArchiveMode.Create);

        foreach (var frame in frames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = archive.CreateEntry(Path.GetFileName(frame), CompressionLevel.Fastest);
            using var frameFile = File.OpenRead(frame);
            using var entryStream = await entry.OpenAsync(cancellationToken);
            await frameFile.CopyToAsync(entryStream, cancellationToken);
        }
    }
}