using System.Text;
using COne.Application.Files;
using COne.Infrastructure.Antivirus;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace COne.Infrastructure.Tests.Antivirus;

public sealed class ClamAvReplyTests
{
    [Theory]
    [InlineData("stream: OK\0", false, null)]
    [InlineData("stream: Eicar-Test-Signature FOUND\0", true, "Eicar-Test-Signature")]
    [InlineData("stream: Win.Test.EICAR_HDB-1 FOUND", true, "Win.Test.EICAR_HDB-1")]
    public void Parse_reads_clean_and_infected_replies(string reply, bool infected, string? virus)
    {
        var result = ClamAvScanner.Parse(reply);

        result.Infected.ShouldBe(infected);
        result.VirusName.ShouldBe(virus);
    }

    [Fact]
    public void Parse_treats_a_refused_stream_as_an_error_never_as_clean()
    {
        Should.Throw<InvalidOperationException>(() => ClamAvScanner.Parse("INSTREAM size limit exceeded. ERROR\0"));
    }
}

/// <summary>A real clamd with the stack's clamd.conf (CT-104). The image ships with signatures, so no download is needed.</summary>
public sealed class ClamAvFixture : IAsyncLifetime
{
    private const int Port = 3310;

    public IContainer Container { get; } = new ContainerBuilder("docker.io/clamav/clamav:1.4")
        .WithResourceMapping(File.ReadAllBytes(RepositoryFile("deploy", "clamav", "clamd.conf")), FilePath.Of("/etc/clamav/clamd.conf"))
        .WithPortBinding(Port, assignRandomHostPort: true)
        // clamd only opens its port once the signatures are loaded.
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(Port, o => o.WithTimeout(TimeSpan.FromMinutes(6))))
        .Build();

    public ClamAvScanner Scanner() => new(new AntivirusOptions { Host = Container.Hostname, Port = Container.GetMappedPublicPort(Port) });

    public Task InitializeAsync() => Container.StartAsync();

    public async Task DisposeAsync() => await Container.DisposeAsync();

    private static string RepositoryFile(params string[] parts)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine([directory.FullName, .. parts]);
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException(string.Join('/', parts));
    }
}

[Trait("Category", "Integration")]
public sealed class ClamAvScannerTests(ClamAvFixture clamav) : IClassFixture<ClamAvFixture>
{
    // The EICAR test file, built at run time so scanners on developer machines do not flag this source file.
    private static readonly byte[] Eicar = Encoding.ASCII.GetBytes(
        string.Concat(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$", "EICAR-STANDARD-ANTIVIRUS", "-TEST-FILE!$H+H*"));

    [Fact]
    public async Task ScanAsync_finds_the_eicar_test_file()
    {
        using var content = new MemoryStream(Eicar);

        var result = await clamav.Scanner().ScanAsync(content, CancellationToken.None);

        result.Infected.ShouldBeTrue();
        result.VirusName.ShouldNotBeNull().ShouldContain("Eicar", Case.Insensitive);
    }

    [Fact]
    public async Task ScanAsync_passes_a_clean_file()
    {
        using var content = new MemoryStream("Lịch nghỉ Tết 2027"u8.ToArray());

        (await clamav.Scanner().ScanAsync(content, CancellationToken.None)).ShouldBe(VirusScanResult.Clean);
    }

    [Fact]
    public async Task ScanAsync_accepts_a_file_at_the_upload_limit()
    {
        // 100 MB: above clamd's built-in stream limit, below the 110 MB of deploy/clamav/clamd.conf.
        using var content = new MemoryStream(RandomBytes(100 * 1024 * 1024));

        (await clamav.Scanner().ScanAsync(content, CancellationToken.None)).Infected.ShouldBeFalse();
    }

    [Fact]
    public async Task ScanAsync_refuses_a_stream_above_the_configured_limit_and_never_calls_it_clean()
    {
        // Proves the mounted clamd.conf is the one in effect: 115 MB is above its StreamMaxLength.
        using var content = new MemoryStream(RandomBytes(115 * 1024 * 1024));

        var exception = await Should.ThrowAsync<Exception>(() => clamav.Scanner().ScanAsync(content, CancellationToken.None));

        exception.Message.ShouldContain("ClamAV");
    }

    [Fact]
    public void Parse_reports_encrypted_and_oversized_archives_as_incomplete()
    {
        ClamAvScanner.Parse("stream: Heuristics.Encrypted.Zip FOUND\0").Incomplete.ShouldBeTrue();
        ClamAvScanner.Parse("stream: Heuristics.Limits.Exceeded.MaxFileSize FOUND\0").Incomplete.ShouldBeTrue();
        ClamAvScanner.Parse("stream: Heuristics.Encrypted.Zip FOUND\0").Infected.ShouldBeFalse();
    }

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(104).NextBytes(bytes);
        return bytes;
    }
}
