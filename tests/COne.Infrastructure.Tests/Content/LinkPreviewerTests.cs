using System.Net;
using COne.Infrastructure.Content;
using Microsoft.Extensions.Logging.Abstractions;

namespace COne.Infrastructure.Tests.Content;

/// <summary>SSRF guards and title parsing for link previews (CT-042). No network is used.</summary>
public sealed class LinkPreviewerTests
{
    private static LinkPreviewer Create(IPAddress resolved, params string[] internalHosts) =>
        new(new LinkPreviewOptions { InternalHosts = internalHosts, Timeout = TimeSpan.FromSeconds(1) }, TimeProvider.System,
            NullLogger<LinkPreviewer>.Instance, (_, _) => Task.FromResult(new[] { resolved }));

    [Theory]
    [InlineData("https://example.com/a", true)]
    [InlineData("http://example.com", true)]
    [InlineData("https://example.com:8443/", false)]
    [InlineData("ftp://example.com/", false)]
    [InlineData("https://user:secret@example.com/", false)]
    [InlineData("file:///etc/passwd", false)]
    public void IsAllowedUrl_accepts_http_and_https_on_default_ports_only(string url, bool allowed)
    {
        LinkPreviewer.IsAllowedUrl(new Uri(url)).ShouldBe(allowed);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("169.254.169.254")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("fe80::1")]
    [InlineData("::ffff:127.0.0.1")]
    public void Loopback_link_local_and_multicast_are_never_contacted_even_when_allowed(string address)
    {
        Create(IPAddress.Parse(address), "*.tma.com.vn").MayConnect("wiki.tma.com.vn", IPAddress.Parse(address)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.1")]
    [InlineData("192.168.1.10")]
    [InlineData("100.64.0.1")]
    [InlineData("fd00::1")]
    public void Private_addresses_are_used_only_for_allowed_internal_hosts(string address)
    {
        var ip = IPAddress.Parse(address);
        var previewer = Create(ip, "*.tma.com.vn", "intranet");

        previewer.MayConnect("wiki.tma.com.vn", ip).ShouldBeTrue();
        previewer.MayConnect("intranet", ip).ShouldBeTrue();
        previewer.MayConnect("tma.com.vn", ip).ShouldBeFalse();
        previewer.MayConnect("evil.example", ip).ShouldBeFalse();
        previewer.MayConnect("wiki.tma.com.vn.evil.example", ip).ShouldBeFalse();
    }

    [Fact]
    public void Public_addresses_are_allowed_for_any_host()
    {
        Create(IPAddress.Parse("93.184.215.14")).MayConnect("example.com", IPAddress.Parse("93.184.215.14")).ShouldBeTrue();
    }

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://localhost/")]
    [InlineData("http://10.0.0.5/")]
    public async Task GetTitleAsync_returns_nothing_for_blocked_addresses_without_contacting_them(string url)
    {
        using var previewer = Create(IPAddress.Loopback);

        (await previewer.GetTitleAsync(new Uri(url), CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task GetTitleAsync_respects_the_switch()
    {
        using var previewer = new LinkPreviewer(new LinkPreviewOptions { Enabled = false }, TimeProvider.System, NullLogger<LinkPreviewer>.Instance,
            (_, _) => throw new InvalidOperationException("DNS must not be used"));

        (await previewer.GetTitleAsync(new Uri("https://example.com/"), CancellationToken.None)).ShouldBeNull();
    }

    [Theory]
    [InlineData("<html><head><title>  Team   wiki </title></head></html>", "Team wiki")]
    [InlineData("<html><head><title>Plain</title><meta property=\"og:title\" content=\"Nicer title\"></head></html>", "Nicer title")]
    [InlineData("<html><head><title>Lịch nghỉ Tết 🎉</title></head></html>", "Lịch nghỉ Tết 🎉")]
    [InlineData("<html><body>No title</body></html>", null)]
    public void ExtractTitle_reads_og_title_or_title(string html, string? expected)
    {
        LinkPreviewer.ExtractTitle(html).ShouldBe(expected);
    }

    [Fact]
    public void ExtractTitle_caps_long_titles()
    {
        var title = LinkPreviewer.ExtractTitle($"<title>{new string('a', 500)}</title>").ShouldNotBeNull();

        title.Length.ShouldBe(LinkPreviewer.MaxTitleLength + 1);
        title.ShouldEndWith("…");
    }

    [Fact]
    public void Options_match_exact_hosts_and_subdomain_patterns()
    {
        var options = new LinkPreviewOptions { InternalHosts = ["*.tma.com.vn", "intranet"] };

        options.AllowsInternal("Wiki.TMA.com.vn.").ShouldBeTrue();
        options.AllowsInternal("intranet").ShouldBeTrue();
        options.AllowsInternal("tma.com.vn").ShouldBeFalse();
        options.AllowsInternal("xtma.com.vn").ShouldBeFalse();
        options.AllowsInternal("intranet.evil.example").ShouldBeFalse();
    }
}
