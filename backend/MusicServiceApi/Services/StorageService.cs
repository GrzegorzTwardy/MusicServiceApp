using Amazon.S3;
using Amazon.S3.Model;

namespace MusicServiceApi.Services;

public interface IStorageService
{
    string BuildPublicKey(string fileId);
    string GeneratePreSignedRetrievalUrl(string objectKey, string? contentType);
    string GeneratePreSignedUploadUrl(string objectKey, string contentType);
    string GetPublicDownloadUrl(string objectKey);
    Task<string?> DownloadToTempFileAsync(string objectKey, CancellationToken cancellationToken);
    Task PutPublicObjectAsync(string objectKey, Stream fileStream, CancellationToken cancellationToken);
    Task CopyPrivateObjectSameBucket(string sourceKey, string destinationKey);
    Task DeletePublicObjectAsync(string objectKey, CancellationToken cancellationToken);
    Task DeletePrivateObjectAsync(string objectKey, CancellationToken cancellationToken);
}

public class StorageService : IStorageService
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _privateBucket;
    private readonly string _publicBucket;
    private readonly string _cdnDomain;

    public StorageService(IAmazonS3 client, IConfiguration config)
    {
        _s3Client = client;
        _privateBucket = config["ObjectStorage:Buckets:Private"]
            ?? throw new InvalidOperationException("Missing configuration for ObjectStorage:Buckets:Private");
        _publicBucket = config["ObjectStorage:Buckets:Public"]
            ?? throw new InvalidOperationException("Missing configuration for ObjectStorage:Buckets:Public"); ;
        _cdnDomain = config["ObjectStorage:PublicUrl"]
            ?? throw new InvalidOperationException("Missing configuration for ObjectStorage:PublicUrl"); ;
    }

    public string GeneratePreSignedRetrievalUrl(string objectKey, string? mimeType = null) // GET
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _privateBucket,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddMinutes(15),
            Protocol = Protocol.HTTPS // might need to change if R2 will be replaced with loacl MinIO
        };

        // optionally setting content-type to the one that exists in the databse
        if (!string.IsNullOrWhiteSpace(mimeType))
        {
            request.ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentType = mimeType
            };
        }

        return _s3Client.GetPreSignedURL(request);
    }

    public string GeneratePreSignedUploadUrl(string objectKey, string contentType) // PUT (R2 doesn't use POST)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _privateBucket,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            Expires = DateTime.UtcNow.AddMinutes(15),
            ContentType = contentType,
            Protocol = Protocol.HTTPS // might need to change if R2 will be replaced with loacl MinIO
        };

        return _s3Client.GetPreSignedURL(request);
    }

    public string BuildPublicKey(string fileId)
        => $"{fileId}-preview.mp3";

    // klient chce pobrać publiczne utwory GET (nie mylić z pobieraniem oryginału):
    public string GetPublicDownloadUrl(string objectKey)
    {
        return $"{_cdnDomain.TrimEnd('/')}/{BuildPublicKey(objectKey)}";
    }

    // 2 etap uploadu: backend weryfikuje istnienie obiektu w track-originals
    public async Task<string?> DownloadToTempFileAsync(string objectKey, CancellationToken cancellationToken)
    {
        var request = new GetObjectRequest
        {
            BucketName = _privateBucket,
            Key = objectKey
        };

        var tempFilePath = Path.Combine(
            Path.GetTempPath(), $"{Guid.NewGuid()}{Path.GetExtension(objectKey)}"
        );

        var success = false;

        try
        {
            using var response = await _s3Client.GetObjectAsync(request, cancellationToken);
            using var responseStream = response.ResponseStream;
            using var targetStream = File.Create(tempFilePath);

            await responseStream.CopyToAsync(targetStream, cancellationToken);

            success = true;
            return tempFilePath;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        finally
        {
            // cleaning up the file after an error occured
            if (!success)
            {
                if (File.Exists(tempFilePath))
                {
                    try
                    {
                        File.Delete(tempFilePath);
                    }
                    catch { }
                }
            }
        }
    }

    public async Task PutPublicObjectAsync(
        string objectKey,
        Stream fileStream,
        CancellationToken cancellationToken
    )
    {
        var request = new PutObjectRequest
        {
            BucketName = _publicBucket,
            Key = BuildPublicKey(objectKey),
            ContentType = "audio/mpeg",
            InputStream = fileStream,
            DisablePayloadSigning = true // Wyłącza strumieniowe podpisywanie chunków (STREAMING-AWS4...) - R2 nie obsługuje
        };

        await _s3Client.PutObjectAsync(request, cancellationToken);
    }

    private async Task CopyObjectSameBucketAsync(string sourceKey, string destinationKey, string bucketName)
    {
        var request = new CopyObjectRequest
        {
            SourceBucket = bucketName,
            SourceKey = sourceKey,
            DestinationBucket = bucketName,
            DestinationKey = destinationKey
        };

        await _s3Client.CopyObjectAsync(request);
    }

    public async Task CopyPrivateObjectSameBucket(string sourceKey, string destinationKey)
    {
        await CopyObjectSameBucketAsync(sourceKey, destinationKey, _privateBucket);
    }

    private async Task DeleteObjectAsync(string objectKey, string bucketName, CancellationToken cancellationToken)
    {
        var request = new DeleteObjectRequest
        {
            BucketName = bucketName,
            Key = objectKey
        };

        await _s3Client.DeleteObjectAsync(request, cancellationToken);
    }

    public async Task DeletePublicObjectAsync(string objectKey, CancellationToken cancellationToken)
    {
        await DeleteObjectAsync(objectKey, _publicBucket, cancellationToken);
    }

    public async Task DeletePrivateObjectAsync(string objectKey, CancellationToken cancellationToken)
    {
        await DeleteObjectAsync(objectKey, _privateBucket, cancellationToken);
    }
}
