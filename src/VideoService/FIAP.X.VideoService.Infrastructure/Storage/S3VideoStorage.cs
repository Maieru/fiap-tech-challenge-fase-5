using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using FIAP.X.Shared.Results;
using FIAP.X.VideoService.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace FIAP.X.VideoService.Infrastructure.Storage;

public sealed class S3VideoStorage(IAmazonS3 client, string bucket, ILogger<S3VideoStorage> logger) : IVideoStorage
{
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

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = key }, cancellationToken);
        }
        catch (Exception error) when (error is AmazonServiceException or HttpRequestException or IOException or OperationCanceledException)
        {
            logger.LogWarning(error, "Could not remove object {ObjectKey} after the database rejected the upload.", key);
        }
    }
}