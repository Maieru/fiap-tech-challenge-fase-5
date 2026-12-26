using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using FIAP.X.Shared.Messaging;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using Microsoft.Extensions.Logging;
using System.Net;

namespace FIAP.X.VideoService.Infrastructure.Storage;

public sealed class S3VideoStorage(IAmazonS3 client, string bucket, ILogger<S3VideoStorage> logger) : IVideoStorage
{
    public async Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = bucket,
                Key = key
            }, cancellationToken);

            // Transfer ownership so disposing the S3 response does not close the download.
            var stream = response.ResponseStream;
            response.ResponseStream = null;
            return Result<Stream>.Success(stream);
        }
        catch (AmazonS3Exception error) when (error.ErrorCode == "NoSuchKey" ||
            (error.StatusCode == HttpStatusCode.NotFound && error.ErrorCode != "NoSuchBucket"))
        {
            return Result<Stream>.Failure(Error.NotFound("Video not found."));
        }
        catch (Exception error) when (error is AmazonServiceException or HttpRequestException or IOException)
        {
            logger.LogError(error, "Could not open video object {ObjectKey}.", key);
            return Result<Stream>.Failure(Error.InternalServerError("The requested file could not be read."));
        }
    }

    public async Task<Error> UploadAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        try
        {
            await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = content,
                ContentType = "application/octet-stream",
                AutoCloseStream = false,
                UseChunkEncoding = false
            }, cancellationToken);

            return Error.None;
        }
        catch (Exception error) when (error is AmazonServiceException or HttpRequestException or IOException)
        {
            logger.LogError(error, "Could not upload video object {ObjectKey}.", key);
            return Error.InternalServerError("The original video could not be stored.");
        }
    }

    public async Task<Error> DeleteVideoAsync(Guid videoId, string originalKey, CancellationToken cancellationToken)
    {
        try
        {
            // Stop new downloads before enumerating every output, including redelivered jobs.
            await RemoveObjectAsync(originalKey, cancellationToken);
            var request = new ListObjectsV2Request { BucketName = bucket, Prefix = VideoObjectKeys.OutputPrefix(videoId) };
            do
            {
                var page = await client.ListObjectsV2Async(request, cancellationToken);
                foreach (var output in page.S3Objects ?? [])
                    await RemoveObjectAsync(output.Key, cancellationToken);

                request.ContinuationToken = page.NextContinuationToken;
            }
            while (!string.IsNullOrEmpty(request.ContinuationToken));

            return Error.None;
        }
        catch (Exception error) when (error is AmazonServiceException or HttpRequestException or IOException)
        {
            logger.LogError(error, "Could not remove files for video {VideoId}.", videoId);
            return Error.InternalServerError("The video files could not be deleted.");
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await RemoveObjectAsync(key, cancellationToken);
        }
        catch (Exception error) when (error is AmazonServiceException or HttpRequestException or IOException or OperationCanceledException)
        {
            logger.LogWarning(error, "Could not remove object {ObjectKey} after the database rejected the upload.", key);
        }
    }

    private async Task RemoveObjectAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = key }, cancellationToken);
        }
        catch (AmazonS3Exception error) when (error.ErrorCode == "NoSuchKey")
        {
            // A previous attempt already removed this object.
        }
    }
}