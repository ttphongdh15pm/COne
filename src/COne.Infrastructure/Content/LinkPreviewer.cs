using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AngleSharp.Html.Parser;
using COne.Application.Content;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Content;

/// <summary>
/// Reads the &lt;title&gt; (or og:title) of a page for comment link previews (CT-042), with SSRF guards:
/// only http/https on ports 80 and 443; every connection, redirects included, goes to an address checked in
/// <see cref="ConnectAsync"/> after DNS resolution (so DNS rebinding cannot switch it); private addresses only for allowed
/// internal host names; at most 3 redirects, 256 KB of HTML and the configured timeout. Results are cached.
/// </summary>
public sealed partial class LinkPreviewer : ILinkPreviewer, IDisposable
{
    public const int MaxBytes = 256 * 1024;
    public const int MaxTitleLength = 200;
    private const int MaxCacheEntries = 2000;
    private static readonly TimeSpan FoundLifetime = TimeSpan.FromHours(6);
    private static readonly TimeSpan MissingLifetime = TimeSpan.FromMinutes(30);

    private readonly LinkPreviewOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<LinkPreviewer> _logger;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, (string? Title, DateTimeOffset Expires)> _cache = new(StringComparer.Ordinal);
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve;

    /// <param name="options">Allowed internal hosts and timeout.</param>
    /// <param name="time">Clock for the cache.</param>
    /// <param name="logger">Failures are logged at debug level, without the full address.</param>
    /// <param name="resolve">DNS lookup; tests replace it.</param>
    public LinkPreviewer(
        LinkPreviewOptions options, TimeProvider time, ILogger<LinkPreviewer> logger, Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null)
    {
        _options = options;
        _time = time;
        _logger = logger;
        _resolve = resolve ?? ((host, ct) => Dns.GetHostAddressesAsync(host, ct));
        var handler = new SocketsHttpHandler
        {
            // A proxy would be the address we connect to and would hide the real target from the checks below.
            UseProxy = false,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 3,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = options.Timeout,
            ConnectCallback = ConnectAsync,
        };
        _http = new HttpClient(handler) { Timeout = options.Timeout };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("COne-LinkPreview/1.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml");
    }

    public async Task<string?> GetTitleAsync(Uri url, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!_options.Enabled || !IsAllowedUrl(url))
        {
            return null;
        }

        var key = url.AbsoluteUri;
        var now = _time.GetUtcNow();
        if (_cache.TryGetValue(key, out var cached) && cached.Expires > now)
        {
            return cached.Title;
        }

        var title = await FetchAsync(url, cancellationToken).ConfigureAwait(false);
        if (_cache.Count >= MaxCacheEntries)
        {
            _cache.Clear();
        }

        _cache[key] = (title, now + (title is null ? MissingLifetime : FoundLifetime));
        return title;
    }

    /// <summary>http or https, default port, a host name or address, no user name or password in the link.</summary>
    public static bool IsAllowedUrl(Uri url) =>
        url is { IsAbsoluteUri: true } && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
        && url.IsDefaultPort && string.IsNullOrEmpty(url.UserInfo) && !string.IsNullOrEmpty(url.Host);

    /// <summary>Addresses never contacted: this machine, link-local (cloud metadata), multicast, unspecified.</summary>
    public static bool IsForbidden(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)
            || address.IsIPv6LinkLocal || address.IsIPv6Multicast)
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 0 || (b[0] == 169 && b[1] == 254) || b[0] >= 224;
        }

        return false;
    }

    /// <summary>Company-network addresses: RFC 1918, carrier-grade NAT, IPv6 unique local and site-local.</summary>
    public static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();
            return (bytes[0] & 0xFE) == 0xFC || address.IsIPv6SiteLocal;
        }

        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] is >= 64 and <= 127);
    }

    /// <summary>Whether <paramref name="address"/> may be contacted for <paramref name="host"/>.</summary>
    public bool MayConnect(string host, IPAddress address) =>
        !IsForbidden(address) && (!IsPrivate(address) || _options.AllowsInternal(host));

    private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var port = context.DnsEndPoint.Port;
        if (port is not (80 or 443))
        {
            throw new HttpRequestException("Port not allowed for link previews.");
        }

        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await _resolve(host, cancellationToken).ConfigureAwait(false);
        var target = addresses.FirstOrDefault(a => MayConnect(host, a))
            ?? throw new HttpRequestException("Address not allowed for link previews.");
        var socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(target, port), cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async Task<string?> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!response.IsSuccessStatusCode || mediaType is not ("text/html" or "application/xhtml+xml"))
            {
                return null;
            }

            var html = await ReadLimitedAsync(response, cancellationToken).ConfigureAwait(false);
            return ExtractTitle(html);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or IOException or InvalidOperationException
                                          && !cancellationToken.IsCancellationRequested)
        {
            LogPreviewFailed(_logger, url.Host, error.GetType().Name);
            return null;
        }
    }

    private static async Task<string> ReadLimitedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var buffer = new byte[MaxBytes];
        var total = 0;
        int read;
        while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
        }

        var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
        Encoding encoding;
        try
        {
            encoding = string.IsNullOrEmpty(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset);
        }
        catch (ArgumentException)
        {
            encoding = Encoding.UTF8;
        }

        return encoding.GetString(buffer, 0, total);
    }

    /// <summary>og:title first (sites put the readable title there), then &lt;title&gt;; spaces collapsed, length capped.</summary>
    public static string? ExtractTitle(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var title = document.QuerySelector("meta[property='og:title']")?.GetAttribute("content") ?? document.Title;
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var text = string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= MaxTitleLength ? text : text[..MaxTitleLength].TrimEnd() + "…";
    }

    public void Dispose() => _http.Dispose();

    [LoggerMessage(EventId = 4201, Level = LogLevel.Debug, Message = "No link preview for {Host}: {Reason}")]
    private static partial void LogPreviewFailed(ILogger logger, string host, string reason);
}
