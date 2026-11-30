using COne.Application.Files;

namespace COne.Application.Tests.Files;

public sealed class UploadServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid CommunityId = Guid.CreateVersion7();
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly UploadPurpose Documents = new("documents");
    private static readonly UploadPurpose Covers = new("covers", 5 * UploadLimits.MiB, ["image/png", "image/jpeg"]);

    private readonly FakeStorage _storage = new();

    private UploadService Service(UploadLimits? limits = null) => new(_storage, limits ?? new UploadLimits(), new FixedTime(Now));

    [Fact]
    public async Task Small_files_get_one_upload_url_and_a_scoped_key()
    {
        var result = await Service().StartAsync(Documents, CommunityId, UserId, "Báo cáo Q4.PDF", "application/pdf", 1_000, CancellationToken.None);

        result.Status.ShouldBe(UploadStatus.Ok);
        var ticket = result.Ticket.ShouldNotBeNull();
        ticket.Url.ShouldNotBeNull();
        ticket.UploadId.ShouldBeNull();
        ticket.Parts.ShouldBeEmpty();
        ticket.Key.ShouldStartWith($"documents/{CommunityId:N}/{UserId:N}/");
        ticket.Key.ShouldEndWith(".pdf");
        ticket.Key.ShouldNotContain("Báo");
        ticket.ExpiresAt.ShouldBe(Now.AddMinutes(15));
        UploadService.Owns(Documents, CommunityId, UserId, ticket.Key).ShouldBeTrue();
    }

    [Fact]
    public async Task Large_files_use_multipart_with_enough_parts()
    {
        var limits = new UploadLimits { MaxFileSizeBytes = 200 * UploadLimits.MiB };

        var result = await Service(limits).StartAsync(Documents, CommunityId, UserId, "video.mp4", "video/mp4", 60 * UploadLimits.MiB, CancellationToken.None);

        var ticket = result.Ticket.ShouldNotBeNull();
        ticket.Url.ShouldBeNull();
        ticket.UploadId.ShouldBe("upload-1");
        ticket.PartSizeBytes.ShouldBe(16 * UploadLimits.MiB);
        ticket.Parts.Select(p => p.PartNumber).ShouldBe([1, 2, 3, 4]);
    }

    [Theory]
    [InlineData("setup.exe", "application/octet-stream", 10, UploadStatus.TypeNotAllowed)]
    [InlineData("a.pdf", "application/pdf", 101 * UploadLimits.MiB, UploadStatus.TooLarge)]
    [InlineData("", "application/pdf", 10, UploadStatus.Invalid)]
    [InlineData("a.pdf", "application/pdf", 0, UploadStatus.Invalid)]
    public async Task StartAsync_checks_the_limits(string fileName, string contentType, long size, UploadStatus expected)
    {
        (await Service().StartAsync(Documents, CommunityId, UserId, fileName, contentType, size, CancellationToken.None)).Status.ShouldBe(expected);
    }

    [Fact]
    public async Task Purposes_add_their_own_size_and_type_limits()
    {
        var service = Service();

        (await service.StartAsync(Covers, CommunityId, UserId, "cover.png", "image/png", 6 * UploadLimits.MiB, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.TooLarge);
        (await service.StartAsync(Covers, CommunityId, UserId, "cover.pdf", "application/pdf", 10, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.TypeNotAllowed);
        (await service.StartAsync(Covers, CommunityId, UserId, "cover.png", "image/png", 10, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.Ok);
    }

    [Fact]
    public async Task CompleteAsync_refuses_keys_of_another_user_or_community()
    {
        var ticket = (await Service().StartAsync(Documents, CommunityId, UserId, "a.pdf", "application/pdf", 10, CancellationToken.None)).Ticket.ShouldNotBeNull();
        _storage.Objects[ticket.Key] = new StoredObject(ticket.Key, 10, "application/pdf");

        (await Service().CompleteAsync(Documents, CommunityId, Guid.CreateVersion7(), ticket.Key, null, null, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.NotFound);
        (await Service().CompleteAsync(Documents, Guid.CreateVersion7(), UserId, ticket.Key, null, null, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.NotFound);
        (await Service().CompleteAsync(Covers, CommunityId, UserId, ticket.Key, null, null, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.NotFound);
        (await Service().CompleteAsync(Documents, CommunityId, UserId, ticket.Key + "/../x", null, null, CancellationToken.None))
            .Status.ShouldBe(UploadStatus.NotFound);
    }

    [Fact]
    public async Task CompleteAsync_returns_the_stored_object()
    {
        var ticket = (await Service().StartAsync(Documents, CommunityId, UserId, "a.pdf", "application/pdf", 10, CancellationToken.None)).Ticket.ShouldNotBeNull();
        _storage.Objects[ticket.Key] = new StoredObject(ticket.Key, 10, "application/pdf");

        var result = await Service().CompleteAsync(Documents, CommunityId, UserId, ticket.Key, null, null, CancellationToken.None);

        result.Status.ShouldBe(UploadStatus.Ok);
        result.Object.ShouldNotBeNull().SizeBytes.ShouldBe(10);
    }

    [Fact]
    public async Task CompleteAsync_moves_the_file_to_a_key_no_upload_url_can_write()
    {
        // CT-104: a second PUT to the still-valid upload URL must not replace a file after its clean scan.
        var ticket = (await Service().StartAsync(Documents, CommunityId, UserId, "a.pdf", "application/pdf", 10, CancellationToken.None)).Ticket.ShouldNotBeNull();
        _storage.Objects[ticket.Key] = new StoredObject(ticket.Key, 10, "application/pdf");

        var stored = (await Service().CompleteAsync(Documents, CommunityId, UserId, ticket.Key, null, null, CancellationToken.None)).Object.ShouldNotBeNull();

        stored.Key.ShouldNotBe(ticket.Key);
        stored.Key.ShouldEndWith(".pdf");
        UploadService.Owns(Documents, CommunityId, UserId, stored.Key).ShouldBeTrue();
        _storage.Objects.ShouldContainKey(stored.Key);
        _storage.Objects.ShouldNotContainKey(ticket.Key);
    }

    [Fact]
    public async Task CompleteAsync_deletes_files_that_break_the_limits()
    {
        var ticket = (await Service().StartAsync(Covers, CommunityId, UserId, "c.png", "image/png", 10, CancellationToken.None)).Ticket.ShouldNotBeNull();
        _storage.Objects[ticket.Key] = new StoredObject(ticket.Key, 50 * UploadLimits.MiB, "image/png");

        var result = await Service().CompleteAsync(Covers, CommunityId, UserId, ticket.Key, null, null, CancellationToken.None);

        result.Status.ShouldBe(UploadStatus.TooLarge);
        _storage.Objects.ShouldNotContainKey(ticket.Key);
    }

    [Fact]
    public async Task CompleteAsync_finishes_multipart_uploads_in_part_order()
    {
        var limits = new UploadLimits { MaxFileSizeBytes = 200 * UploadLimits.MiB };
        var ticket = (await Service(limits).StartAsync(Documents, CommunityId, UserId, "v.mp4", "video/mp4", 60 * UploadLimits.MiB, CancellationToken.None))
            .Ticket.ShouldNotBeNull();
        _storage.Objects[ticket.Key] = new StoredObject(ticket.Key, 60 * UploadLimits.MiB, "video/mp4");

        var result = await Service(limits).CompleteAsync(
            Documents, CommunityId, UserId, ticket.Key, ticket.UploadId, [new UploadedPart(2, "b"), new UploadedPart(1, "a")], CancellationToken.None);
        var noParts = await Service(limits).CompleteAsync(Documents, CommunityId, UserId, ticket.Key, ticket.UploadId, [], CancellationToken.None);

        result.Status.ShouldBe(UploadStatus.Ok);
        _storage.CompletedParts.Select(p => p.PartNumber).ShouldBe([1, 2]);
        noParts.Status.ShouldBe(UploadStatus.Invalid);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeStorage : IFileStorage
    {
        private int _uploads;

        public Dictionary<string, StoredObject> Objects { get; } = [];

        public List<UploadedPart> CompletedParts { get; } = [];

        public Task EnsureBucketsAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Uri CreateUploadUrl(StorageBucket bucket, string key, string contentType, TimeSpan validFor) => new($"https://s3.test/{key}?put");

        public Task<string> StartMultipartUploadAsync(StorageBucket bucket, string key, string contentType, CancellationToken cancellationToken) =>
            Task.FromResult($"upload-{++_uploads}");

        public Uri CreatePartUploadUrl(StorageBucket bucket, string key, string uploadId, int partNumber, TimeSpan validFor) =>
            new($"https://s3.test/{key}?part={partNumber}");

        public Task CompleteMultipartUploadAsync(
            StorageBucket bucket, string key, string uploadId, IReadOnlyList<UploadedPart> parts, CancellationToken cancellationToken)
        {
            CompletedParts.AddRange(parts);
            return Task.CompletedTask;
        }

        public Task AbortMultipartUploadAsync(StorageBucket bucket, string key, string uploadId, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<StoredObject?> FindAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) =>
            Task.FromResult(Objects.GetValueOrDefault(key));

        public Uri CreateDownloadUrl(StorageBucket bucket, string key, string fileName, bool inline, TimeSpan validFor) => new($"https://s3.test/{key}?get");

        public Task DeleteAsync(StorageBucket bucket, string key, CancellationToken cancellationToken)
        {
            Objects.Remove(key);
            return Task.CompletedTask;
        }

        public Task<Stream?> OpenReadAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task MoveAsync(StorageBucket from, StorageBucket to, string key, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task CopyAsync(StorageBucket bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken)
        {
            Objects[destinationKey] = Objects[sourceKey] with { Key = destinationKey };
            return Task.CompletedTask;
        }
    }
}
