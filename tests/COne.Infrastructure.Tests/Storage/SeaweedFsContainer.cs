using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace COne.Infrastructure.Tests.Storage;

/// <summary>A throw-away SeaweedFS with the S3 gateway (same image as deploy/compose.yaml).</summary>
public sealed class SeaweedFsContainer : IAsyncDisposable
{
    public const string AccessKey = "test-access-key";
    public const string SecretKey = "test-secret-key-0123456789";
    private const int S3Port = 8333;

    private static readonly string Config =
        $$"""
        { "identities": [ { "name": "test", "credentials": [ { "accessKey": "{{AccessKey}}", "secretKey": "{{SecretKey}}" } ],
            "actions": ["Admin", "Read", "Write", "List", "Tagging"] } ] }
        """;

    private readonly IContainer _container = new ContainerBuilder("docker.io/chrislusf/seaweedfs:3.80")
        // Write the identity file, then start SeaweedFS with the S3 gateway (the JSON holds no single quotes).
        .WithEntrypoint("/bin/sh", "-c")
        .WithCommand($"printf '%s' '{Config}' > /tmp/s3.json && exec weed server -dir=/data -s3 -s3.port={S3Port} -s3.config=/tmp/s3.json -volume.max=10")
        .WithPortBinding(S3Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(S3Port).ForStatusCodeMatching(_ => true)))
        .Build();

    /// <summary>The S3 address as seen from the test process.</summary>
    public Uri Url => new($"http://{_container.Hostname}:{_container.GetMappedPublicPort(S3Port)}");

    public Task StartAsync() => _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
