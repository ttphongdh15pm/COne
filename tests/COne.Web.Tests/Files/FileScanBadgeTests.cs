using Bunit;
using COne.Contracts.Posts;
using COne.Web.Components.Files;
using COne.Web.Localization;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Files;

public sealed class FileScanBadgeTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly TestCulture _culture = new("en");

    public FileScanBadgeTests()
    {
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    [Theory]
    [InlineData(FileScanStates.Pending, "Checking for viruses")]
    [InlineData(FileScanStates.Infected, "a virus was found")]
    [InlineData(FileScanStates.Failed, "could not finish")]
    public void Badge_explains_why_a_file_has_no_link(string status, string text)
    {
        _context.Render<FileScanBadge>(p => p.Add(b => b.Status, status)).Find(".attachment-scan").TextContent.ShouldContain(text);
    }

    [Theory]
    [InlineData(FileScanStates.Clean)]
    [InlineData(null)]
    public void Badge_shows_nothing_for_a_clean_file(string? status)
    {
        _context.Render<FileScanBadge>(p => p.Add(b => b.Status, status)).Markup.Trim().ShouldBeEmpty();
    }
}
