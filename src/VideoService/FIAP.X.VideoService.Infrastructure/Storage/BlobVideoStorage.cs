using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace FIAP.X.VideoService.Infrastructure.Storage;

public sealed class BlobVideoStorage(BlobContainerClient container, ILogger<BlobVideoStorage> logger) : IVideoStorage
{
    public async Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var download = await container.GetBlobClient(key).DownloadStreamingAsync(new BlobDownloadOptions(), cancellationToken);
            return Result<Stream>.Success(download.Value.Content);
        }
        catch (RequestFailedException error) when (error.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            return Result<Stream>.Failure(Error.NotFound("Video not found."));
        }
        catch (Exception error) when (IsStorageError(error))
        {
            logger.LogError(error, "Could not open video object {ObjectKey}.", key);
            return Result<Stream>.Failure(Error.InternalServerError("The requested file could not be read."));
        }
    }

    public async Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        try
        {
            await container.GetBlobClient(key).UploadAsync(content, cancellationToken);
            return Error.None;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            logger.LogError(error, "Could not upload video object {ObjectKey}.", key);
            return Error.InternalServerError("The original video could not be stored.");
        }
    }

    public async Task<Error> DeleteVideoAsync(Guid videoId, string originalKey, CancellationToken cancellationToken)
    {
        try
        {
            await RemoveAsync(originalKey, cancellationToken);
            var options = new GetBlobsOptions { Prefix = VideoObjectKeys.OutputPrefix(videoId) };
            await foreach (var blob in container.GetBlobsAsync(options, cancellationToken))
                await RemoveAsync(blob.Name, cancellationToken);

            return Error.None;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            logger.LogError(error, "Could not remove files for video {VideoId}.", videoId);
            return Error.InternalServerError("The video files could not be deleted.");
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await RemoveAsync(key, cancellationToken);
        }
        catch (Exception error) when (IsStorageError(error) || error is OperationCanceledException)
        {
            logger.LogWarning(error, "Could not remove object {ObjectKey} after the database rejected the upload.", key);
        }
    }

    private async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await container.GetBlobClient(key).DeleteAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);
        }
        catch (RequestFailedException error) when (error.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            // Retrying a partial deletion is safe. A missing container is a configuration error.
        }
    }

    private static bool IsStorageError(Exception error) =>
        error is RequestFailedException or AuthenticationFailedException or HttpRequestException or IOException or AggregateException;
}