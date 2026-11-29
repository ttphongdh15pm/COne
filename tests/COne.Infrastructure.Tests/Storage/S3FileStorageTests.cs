using System.Net;
using System.Net.Http.Headers;
using COne.Application.Files;
using COne.Infrastructure.Storage;

namespace COne.Infrastructure.Tests.Storage;

/// <summary>One SeaweedFS for all storage tests: starting a container per test is slow.</summary>
public sealed class SeaweedFsStorageFixture : IAsyncLifetime
{
    private S3FileStorage? _storage;

    public SeaweedFsContainer Seaweed { get; } = new();

    public S3FileStorage Storage => _storage ?? throw new InvalidOperationException("Not started.");

    public async Task InitializeAsync()
    {
        await Seaweed.StartAsync();
        _storage = new S3FileStorage(
            new StorageOptions { ServiceUrl = Seaweed.Url, PublicUrl = Seaweed.Url, AccessKey = SeaweedFsContainer.AccessKey, SecretKey = SeaweedFsContainer.SecretKey },
            TimeProvider.System);

        // The S3 gateway may need a moment after its port opens.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await Storage.EnsureBucketsAsync(CancellationToken.None);
                break;
            }
            catch (Exception) when (attempt < 30)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
    }

    public async Task DisposeAsync()
    {
        _storage?.Dispose();
        await Seaweed.DisposeAsync();
    }
}

/// <summary>Real SeaweedFS (Testcontainers): the S3 calls and pre-signed URLs a browser would use (CT-005).</summary>
[Trait("Category", "Integration")]
public sealed class S3FileStorageTests(SeaweedFsStorageFixture fixture) : IClassFixture<SeaweedFsStorageFixture>, IDisposable
{
    private readonly HttpClient _browser = new();

    private S3FileStorage Storage => fixture.Storage;

    public void Dispose() => _browser.Dispose();

    private static string NewKey() => $"tests/{Guid.NewGuid():N}.txt";

    private async Task<HttpResponseMessage> PutAsync(Uri url, byte[] body, string? contentType)
    {
        using var content = new ByteArrayContent(body);
        if (contentType is not null)
        {
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        }

        return await _browser.PutAsync(url, content);
    }

    [Fact]
    public async Task EnsureBucketsAsync_can_run_twice()
    {
        await Storage.EnsureBucketsAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Presigned_upload_then_download_returns_the_same_bytes()
    {
        var key = NewKey();
        var body = "xin chào, COne"u8.ToArray();

        using var put = await PutAsync(Storage.CreateUploadUrl(StorageBucket.Uploads, key, "text/plain", TimeSpan.FromMinutes(5)), body, "text/plain");
        var stored = await Storage.FindAsync(StorageBucket.Uploads, key, CancellationToken.None);
        using var get = await _browser.GetAsync(Storage.CreateDownloadUrl(StorageBucket.Uploads, key, "Báo cáo.txt", inline: false, TimeSpan.FromMinutes(5)));

        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        stored.ShouldNotBeNull();
        stored.SizeBytes.ShouldBe(body.Length);
        stored.ContentType.ShouldBe("text/plain");
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await get.Content.ReadAsByteArrayAsync()).ShouldBe(body);
        get.Content.Headers.ContentDisposition?.ToString().ShouldContain("attachment");
    }

    [Fact]
    public async Task Upload_url_rejects_a_different_content_type()
    {
        var url = Storage.CreateUploadUrl(StorageBucket.Uploads, NewKey(), "text/plain", TimeSpan.FromMinutes(5));

        using var put = await PutAsync(url, [1, 2, 3], "application/x-msdownload");

        put.IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task Unsigned_and_expired_urls_are_refused()
    {
        var key = NewKey();
        using (var put = await PutAsync(Storage.CreateUploadUrl(StorageBucket.Uploads, key, "text/plain", TimeSpan.FromMinutes(5)), [42], "text/plain"))
        {
            put.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var expiring = Storage.CreateDownloadUrl(StorageBucket.Uploads, key, "a.txt", inline: true, TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromSeconds(3));

        using var expired = await _browser.GetAsync(expiring);
        using var unsigned = await _browser.GetAsync(new Uri(fixture.Seaweed.Url, $"cone-uploads/{key}"));

        expired.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        unsigned.IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task Multipart_upload_joins_the_parts()
    {
        var key = NewKey();
        var first = new byte[5 * 1024 * 1024];
        Random.Shared.NextBytes(first);
        var second = "tail"u8.ToArray();

        var uploadId = await Storage.StartMultipartUploadAsync(StorageBucket.Uploads, key, "text/plain", CancellationToken.None);
        var parts = new List<UploadedPart>();
        foreach (var (number, bytes) in new[] { (1, first), (2, second) })
        {
            using var put = await PutAsync(
                Storage.CreatePartUploadUrl(StorageBucket.Uploads, key, uploadId, number, TimeSpan.FromMinutes(5)), bytes, contentType: null);
            put.StatusCode.ShouldBe(HttpStatusCode.OK);
            parts.Add(new UploadedPart(number, put.Headers.ETag.ShouldNotBeNull().Tag));
        }

        await Storage.CompleteMultipartUploadAsync(StorageBucket.Uploads, key, uploadId, parts, CancellationToken.None);

        var stored = await Storage.FindAsync(StorageBucket.Uploads, key, CancellationToken.None);
        stored.ShouldNotBeNull();
        stored.SizeBytes.ShouldBe(first.Length + second.Length);
    }

    [Fact]
    public async Task Aborted_multipart_upload_leaves_nothing()
    {
        var key = NewKey();
        var uploadId = await Storage.StartMultipartUploadAsync(StorageBucket.Uploads, key, "text/plain", CancellationToken.None);

        await Storage.AbortMultipartUploadAsync(StorageBucket.Uploads, key, uploadId, CancellationToken.None);

        (await Storage.FindAsync(StorageBucket.Uploads, key, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Delete_removes_the_object()
    {
        var key = NewKey();
        using (await PutAsync(Storage.CreateUploadUrl(StorageBucket.Uploads, key, "text/plain", TimeSpan.FromMinutes(5)), [1], "text/plain"))
        {
        }

        await Storage.DeleteAsync(StorageBucket.Uploads, key, CancellationToken.None);

        (await Storage.FindAsync(StorageBucket.Uploads, key, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public void Credentials_are_read_from_the_seaweedfs_identity_file()
    {
        var (accessKey, secretKey) = StorageOptions.ReadSeaweedCredentials(
            """{ "identities": [ { "name": "cone", "credentials": [ { "accessKey": "AK", "secretKey": "SK" } ], "actions": ["Admin"] } ] }""");

        accessKey.ShouldBe("AK");
        secretKey.ShouldBe("SK");
    }
}
