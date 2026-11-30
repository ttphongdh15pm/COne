using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using COne.Application.Files;

namespace COne.Infrastructure.Storage;

/// <summary>
/// <see cref="IFileStorage"/> over the S3 protocol. AWSSDK.S3 is used only as an S3 client pointed at the internal
/// store; nothing calls AWS (ADR-0001). Path-style addressing works with SeaweedFS, Garage and most S3 servers.
/// </summary>
public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private readonly StorageOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly AmazonS3Client _client;
    private readonly AmazonS3Client _presigner;

    public S3FileStorage(StorageOptions options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _timeProvider = timeProvider;
        var credentials = new BasicAWSCredentials(options.AccessKey, options.SecretKey);
        _client = new AmazonS3Client(credentials, Config(options.ServiceUrl, options.Region));

        // Signing is local; this client only builds URLs for the public address.
        _presigner = new AmazonS3Client(credentials, Config(options.PublicUrl, options.Region));
    }

    public async Task EnsureBucketsAsync(CancellationToken cancellationToken)
    {
        var existing = (await _client.ListBucketsAsync(cancellationToken).ConfigureAwait(false)).Buckets?.Select(b => b.BucketName).ToHashSet()
            ?? [];
        foreach (var bucket in new[] { _options.UploadsBucket, _options.PreviewsBucket, _options.QuarantineBucket })
        {
            if (!existing.Contains(bucket))
            {
                try
                {
                    await _client.PutBucketAsync(new PutBucketRequest { BucketName = bucket }, cancellationToken).ConfigureAwait(false);
                }
                catch (AmazonS3Exception exception) when (exception.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
                {
                    // Another instance created it first.
                }
            }
        }
    }

    public Uri CreateUploadUrl(StorageBucket bucket, string key, string contentType, TimeSpan validFor) =>
        Presign(new GetPreSignedUrlRequest
        {
            BucketName = Name(bucket),
            Key = key,
            Verb = HttpVerb.PUT,
            ContentType = contentType,
            Expires = ExpiresAt(validFor),
        });

    public async Task<string> StartMultipartUploadAsync(StorageBucket bucket, string key, string contentType, CancellationToken cancellationToken)
    {
        var response = await _client.InitiateMultipartUploadAsync(
            new InitiateMultipartUploadRequest { BucketName = Name(bucket), Key = key, ContentType = contentType }, cancellationToken)
            .ConfigureAwait(false);
        return response.UploadId;
    }

    public Uri CreatePartUploadUrl(StorageBucket bucket, string key, string uploadId, int partNumber, TimeSpan validFor) =>
        Presign(new GetPreSignedUrlRequest
        {
            BucketName = Name(bucket),
            Key = key,
            Verb = HttpVerb.PUT,
            UploadId = uploadId,
            PartNumber = partNumber,
            Expires = ExpiresAt(validFor),
        });

    public Task CompleteMultipartUploadAsync(
        StorageBucket bucket, string key, string uploadId, IReadOnlyList<UploadedPart> parts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return _client.CompleteMultipartUploadAsync(
            new CompleteMultipartUploadRequest
            {
                BucketName = Name(bucket),
                Key = key,
                UploadId = uploadId,
                PartETags = [.. parts.Select(p => new PartETag(p.PartNumber, p.ETag))],
            },
            cancellationToken);
    }

    public Task AbortMultipartUploadAsync(StorageBucket bucket, string key, string uploadId, CancellationToken cancellationToken) =>
        _client.AbortMultipartUploadAsync(
            new AbortMultipartUploadRequest { BucketName = Name(bucket), Key = key, UploadId = uploadId }, cancellationToken);

    public async Task<StoredObject?> FindAsync(StorageBucket bucket, string key, CancellationToken cancellationToken)
    {
        try
        {
            var metadata = await _client.GetObjectMetadataAsync(
                new GetObjectMetadataRequest { BucketName = Name(bucket), Key = key }, cancellationToken).ConfigureAwait(false);
            return new StoredObject(key, metadata.ContentLength, metadata.Headers.ContentType ?? "application/octet-stream");
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Uri CreateDownloadUrl(StorageBucket bucket, string key, string fileName, bool inline, TimeSpan validFor)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return Presign(new GetPreSignedUrlRequest
        {
            BucketName = Name(bucket),
            Key = key,
            Verb = HttpVerb.GET,
            Expires = ExpiresAt(validFor),

            // RFC 6266 / 5987: UTF-8 names such as Vietnamese ones survive.
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = $"{(inline ? "inline" : "attachment")}; filename*=UTF-8''{Uri.EscapeDataString(fileName)}",
            },
        });
    }

    public Task DeleteAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) =>
        _client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = Name(bucket), Key = key }, cancellationToken);

    // Disposing the response stream releases the connection; the response object holds nothing else.
    public async Task<Stream?> OpenReadAsync(StorageBucket bucket, string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _client.GetObjectAsync(new GetObjectRequest { BucketName = Name(bucket), Key = key }, cancellationToken)
                .ConfigureAwait(false);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task CopyAsync(StorageBucket bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken) =>
        _client.CopyObjectAsync(
            new CopyObjectRequest { SourceBucket = Name(bucket), SourceKey = sourceKey, DestinationBucket = Name(bucket), DestinationKey = destinationKey },
            cancellationToken);

    public async Task MoveAsync(StorageBucket from, StorageBucket to, string key, CancellationToken cancellationToken)
    {
        await _client.CopyObjectAsync(
            new CopyObjectRequest { SourceBucket = Name(from), SourceKey = key, DestinationBucket = Name(to), DestinationKey = key },
            cancellationToken).ConfigureAwait(false);
        await DeleteAsync(from, key, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _client.Dispose();
        _presigner.Dispose();
    }

    private static AmazonS3Config Config(Uri serviceUrl, string region) => new()
    {
        ServiceURL = serviceUrl.ToString().TrimEnd('/'),
        ForcePathStyle = true,
        AuthenticationRegion = region,
        UseHttp = serviceUrl.Scheme == Uri.UriSchemeHttp,

        // Newer SDKs add checksum headers by default; not every S3-compatible server accepts them.
        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
    };

    private Uri Presign(GetPreSignedUrlRequest request)
    {
        request.Protocol = _options.PublicUrl.Scheme == Uri.UriSchemeHttps ? Protocol.HTTPS : Protocol.HTTP;
        return new Uri(_presigner.GetPreSignedURL(request), UriKind.Absolute);
    }

    private DateTime ExpiresAt(TimeSpan validFor) => _timeProvider.GetUtcNow().Add(validFor).UtcDateTime;

    private string Name(StorageBucket bucket) => bucket switch
    {
        StorageBucket.Uploads => _options.UploadsBucket,
        StorageBucket.Previews => _options.PreviewsBucket,
        StorageBucket.Quarantine => _options.QuarantineBucket,
        _ => throw new ArgumentOutOfRangeException(nameof(bucket)),
    };
}
