using System.Net.Http.Json;
using System.Text.Json;
using COne.Application.Notifications;
using COne.Infrastructure.Email;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace COne.Infrastructure.Tests.Email;

/// <summary>Sends through a real SMTP server: Mailpit, the same image as deploy/compose.dev.yaml (CT-080).</summary>
[Trait("Category", "Integration")]
public sealed class SmtpEmailSenderTests : IAsyncLifetime
{
    private const int SmtpPort = 1025;
    private const int ApiPort = 8025;

    private readonly IContainer _mailpit = new ContainerBuilder("docker.io/axllent/mailpit:v1.27")
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(ApiPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(ApiPort).ForPath("/api/v1/messages")))
        .Build();

    public Task InitializeAsync() => _mailpit.StartAsync();

    public async Task DisposeAsync() => await _mailpit.DisposeAsync();

    private SmtpEmailSender Sender() => new(new EmailOptions
    {
        Host = _mailpit.Hostname,
        Port = _mailpit.GetMappedPublicPort(SmtpPort),
        Security = "None",
        FromAddress = "cone@tma.com.vn",
    });

    private HttpClient MailpitApi() => new() { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(ApiPort)}") };

    [Fact]
    public async Task SendAsync_delivers_the_email_with_both_bodies_and_the_unsubscribe_header()
    {
        var message = new EmailMessage(
            "an@tma.com.vn",
            "Nguyễn Văn An",
            "Bài khẩn trong IT: Bảo trì máy chủ",
            "<p>Xin chào</p>",
            "Xin chào",
            new Uri("https://cone.tma.com.vn/notifications/email?type=post.important"));

        await Sender().SendAsync(message, CancellationToken.None);

        using var api = MailpitApi();
        var list = await api.GetFromJsonAsync<JsonElement>("/api/v1/messages", CancellationToken.None);
        var stored = list.GetProperty("messages").EnumerateArray().ShouldHaveSingleItem();
        stored.GetProperty("Subject").GetString().ShouldBe("Bài khẩn trong IT: Bảo trì máy chủ");
        stored.GetProperty("To")[0].GetProperty("Address").GetString().ShouldBe("an@tma.com.vn");
        var id = stored.GetProperty("ID").GetString();
        var headers = await api.GetFromJsonAsync<Dictionary<string, string[]>>($"/api/v1/message/{id}/headers", CancellationToken.None);
        var unsubscribe = string.Concat(headers.ShouldNotBeNull()["List-Unsubscribe"].ShouldHaveSingleItem().Where(c => !char.IsWhiteSpace(c)));
        unsubscribe.ShouldBe("<https://cone.tma.com.vn/notifications/email?type=post.important>");
        var raw = await api.GetStringAsync($"/api/v1/message/{id}/raw", CancellationToken.None);
        raw.ShouldContain("text/html");
        raw.ShouldContain("text/plain");
    }

    [Fact]
    public async Task SendAsync_throws_when_the_server_cannot_be_reached()
    {
        var sender = new SmtpEmailSender(new EmailOptions { Host = "127.0.0.1", Port = 1, Security = "None" });

        await Should.ThrowAsync<Exception>(() => sender.SendAsync(
            new EmailMessage("an@tma.com.vn", "An", "Hi", "<p/>", "-", null), CancellationToken.None));
    }

    [Fact]
    public void IsEnabled_only_with_a_host()
    {
        new SmtpEmailSender(new EmailOptions()).IsEnabled.ShouldBeFalse();
        Sender().IsEnabled.ShouldBeTrue();
    }
}
