using Amazon.S3;
using Amazon.S3.Model;
using FIAP.X.Shared.Results;
using FIAP.X.VideoProcessor.Application;
using System.Net;

namespace FIAP.X.VideoProcessor.Infrastructure;

public sealed class S3VideoObjectStorage(IAmazonS3 client, string bucket) : IVideoObjectStorage
{
    public async Task<Error> DownloadAsync(string key, string localPath, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = bucket,
                Key = key
            }, cancellationToken);

            await using var output = File.Open(localPath, FileMode.CreateNew, FileAccess.Write);
            await response.ResponseStream.CopyToAsync(output, cancellationToken);
            return Error.None;
        }
        catch (AmazonS3Exception error) when (error.ErrorCode == "NoSuchKey" || (error.StatusCode == HttpStatusCode.NotFound && error.ErrorCode != "NoSuchBucket"))
        {
            return Error.NotFound("The source video object was not found.");
        }
        catch (Exception error) when (error is Amazon.Runtime.AmazonServiceException or HttpRequestException)
        {
            return Error.InternalServerError($"The source video could not be downloaded. {error.Message}");
        }
    }

    public async Task<Error> UploadArchiveAsync(string key, string localPath, CancellationToken cancellationToken)
    {
        try
        {
            _ = await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                FilePath = localPath,
                ContentType = "application/zip",
                UseChunkEncoding = false
            }, cancellationToken);

            return Error.None;
        }
        catch (Exception error) when (error is Amazon.Runtime.AmazonServiceException or HttpRequestException)
        {
            return Error.InternalServerError($"The ZIP could not be uploaded. {error.Message}");
        }
    }
}