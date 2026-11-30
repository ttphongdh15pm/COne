using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using COne.Application.Files;
using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Antivirus;

/// <summary>Antivirus section (CT-104): where clamd listens. The default is the <c>antivirus</c> service of the stack.</summary>
public sealed record AntivirusOptions
{
    public const string SectionName = "Antivirus";

    public string Host { get; init; } = "antivirus";

    public int Port { get; init; } = 3310;

    /// <summary>A whole scan, upload of the stream included; large archives take a while.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);

    public static AntivirusOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var host = section["Host"];
        return new AntivirusOptions
        {
            Host = string.IsNullOrWhiteSpace(host) ? "antivirus" : host.Trim(),
            Port = int.TryParse(section["Port"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : 3310,
            Timeout = int.TryParse(section["TimeoutSeconds"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
                ? TimeSpan.FromSeconds(seconds)
                : TimeSpan.FromMinutes(5),
        };
    }
}

/// <summary>
/// Scans with clamd over TCP using its INSTREAM command (CT-104): the file is streamed in chunks, so it never touches the
/// Worker's disk. No client library: the protocol is a few lines. clamd's StreamMaxLength must be above the upload
/// limit (deploy/clamav/clamd.conf); a larger stream is refused, which counts as an error, not as clean.
/// </summary>
public sealed class ClamAvScanner(AntivirusOptions options) : IVirusScanner
{
    private const int ChunkSize = 64 * 1024;

    public async Task<VirusScanResult> ScanAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);
        try
        {
            return await ScanCoreAsync(content, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Our own time limit, not a shutdown: an error to count and retry, never a silent cancel.
            throw new TimeoutException($"ClamAV did not answer within {options.Timeout}.");
        }
    }

    /// <summary>
    /// "stream: OK", "stream: Eicar-Test-Signature FOUND", or "... ERROR". With AlertExceedsMax and AlertEncrypted on
    /// (deploy/clamav/clamd.conf), what clamd could not fully scan comes back as a Heuristics.Limits.Exceeded.* or
    /// Heuristics.Encrypted.* finding: that is an incomplete scan, not a virus.
    /// </summary>
    public static VirusScanResult Parse(string reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        var text = reply.TrimEnd('\0', '\n', '\r', ' ');
        if (text.EndsWith(" OK", StringComparison.Ordinal))
        {
            return VirusScanResult.Clean;
        }

        if (text.EndsWith(" FOUND", StringComparison.Ordinal))
        {
            var name = text[..^" FOUND".Length];
            var colon = name.IndexOf(": ", StringComparison.Ordinal);
            name = (colon >= 0 ? name[(colon + 2)..] : name).Trim();
            var incomplete = name.StartsWith("Heuristics.Limits.Exceeded", StringComparison.Ordinal)
                || name.StartsWith("Heuristics.Encrypted", StringComparison.Ordinal);
            return incomplete ? new VirusScanResult(false, name, Incomplete: true) : new VirusScanResult(true, name);
        }

        throw new InvalidOperationException($"ClamAV did not scan the file: {text}");
    }

    private async Task<VirusScanResult> ScanCoreAsync(Stream content, CancellationToken token)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(options.Host, options.Port, token).ConfigureAwait(false);
        var network = client.GetStream();
        await using (network.ConfigureAwait(false))
        {
            await network.WriteAsync("zINSTREAM\0"u8.ToArray(), token).ConfigureAwait(false);
            var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize + 4);
            try
            {
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(4, ChunkSize), token).ConfigureAwait(false)) > 0)
                {
                    BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)read);
                    await network.WriteAsync(buffer.AsMemory(0, read + 4), token).ConfigureAwait(false);
                }

                await network.WriteAsync(new byte[4], token).ConfigureAwait(false);
            }
            catch (IOException exception)
            {
                // clamd answers and closes when it refuses a stream (for example above StreamMaxLength): keep its reason.
                var reason = await TryReadReplyAsync(network, token).ConfigureAwait(false);
                throw new IOException($"ClamAV closed the stream: {reason ?? exception.Message}", exception);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return Parse(await ReadReplyAsync(network, token).ConfigureAwait(false));
        }
    }

    private static async Task<string?> TryReadReplyAsync(NetworkStream network, CancellationToken token)
    {
        try
        {
            var reply = await ReadReplyAsync(network, token).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(reply) ? null : reply.TrimEnd('\0');
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static async Task<string> ReadReplyAsync(NetworkStream network, CancellationToken cancellationToken)
    {
        var reply = new StringBuilder();
        var buffer = new byte[256];
        int read;
        while ((read = await network.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            reply.Append(Encoding.UTF8.GetString(buffer, 0, read));
            if (Array.IndexOf(buffer, (byte)0, 0, read) >= 0 || reply.Length > 4096)
            {
                break;
            }
        }

        return reply.ToString();
    }
}
