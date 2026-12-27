using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;

namespace FIAP.X.VideoProcessor.Infrastructure;

public sealed class BlobVideoObjectStorage(BlobContainerClient container) : IVideoObjectStorage
{
    public async Task<Error> DownloadAsync(string key, string localPath, CancellationToken cancellationToken)
    {
        try
        {
            var response = await container.GetBlobClient(key).DownloadStreamingAsync(new BlobDownloadOptions(), cancellationToken);
            await using var input = response.Value.Content;
            await using var output = File.Open(localPath, FileMode.CreateNew, FileAccess.Write);
            await input.CopyToAsync(output, cancellationToken);
            return Error.None;
        }
        catch (RequestFailedException error) when (error.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            return Error.NotFound("The source video object was not found.");
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return Error.InternalServerError("The source video could not be downloaded.");
        }
    }

    public async Task<Error> UploadArchiveAsync(string sourceKey, string key, string localPath, CancellationToken cancellationToken)
    {
        var archive = container.GetBlobClient(key);
        try
        {
            var options = new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "application/zip" } };
            await archive.UploadAsync(localPath, options, cancellationToken);

            // The user may have deleted the source while FFmpeg was running.
            if (!(await container.GetBlobClient(sourceKey).ExistsAsync(cancellationToken)).Value)
            {
                await archive.DeleteIfExistsAsync(cancellationToken: cancellationToken);
                return Error.NotFound("The source video was deleted during processing.");
            }

            return Error.None;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return Error.InternalServerError("The ZIP could not be uploaded.");
        }
    }

    private static bool IsStorageError(Exception error) =>
        error is RequestFailedException or AuthenticationFailedException or HttpRequestException or IOException or AggregateException;
}