using System.Reflection;
using NetArchTest.Rules;

namespace COne.Architecture.Tests;

/// <summary>
/// Guard rails for AI-written code: these rules fail the build when a layer reaches into one it must not know.
/// Do not weaken them to make a change pass; fix the design instead (see CLAUDE.md).
/// </summary>
public sealed class LayeringTests
{
    private static readonly Assembly Domain = typeof(COne.Domain.Common.Entity).Assembly;
    private static readonly Assembly Application = typeof(COne.Application.ApplicationServiceCollectionExtensions).Assembly;
    private static readonly Assembly Contracts = typeof(COne.Contracts.Meta.VersionResponse).Assembly;
    private static readonly Assembly Desktop = typeof(COne.Desktop.App).Assembly;
    private static readonly Assembly Web = typeof(COne.Web.Localization.Translator).Assembly;
    private static readonly Assembly Localization = typeof(COne.Localization.Translations).Assembly;

    [Fact]
    public void Domain_depends_on_nothing_else()
    {
        var result = Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny(
                "COne.Application",
                "COne.Infrastructure",
                "COne.Api",
                "COne.Contracts",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_api()
    {
        var result = Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny(
                "COne.Infrastructure",
                "COne.Api",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "Npgsql",
                "Hangfire",
                "Amazon")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Contracts_have_no_project_dependencies()
    {
        var result = Types.InAssembly(Contracts)
            .ShouldNot()
            .HaveDependencyOnAny("COne.Domain", "COne.Application", "COne.Infrastructure", "COne.Api")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Desktop_only_talks_to_the_server_through_contracts()
    {
        var result = Types.InAssembly(Desktop)
            .ShouldNot()
            .HaveDependencyOnAny(
                "COne.Domain",
                "COne.Application",
                "COne.Infrastructure",
                "COne.Api",
                "Microsoft.EntityFrameworkCore",
                "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Web_only_talks_to_the_server_through_contracts()
    {
        var result = Types.InAssembly(Web)
            .ShouldNot()
            .HaveDependencyOnAny(
                "COne.Domain",
                "COne.Application",
                "COne.Infrastructure",
                "COne.Api",
                "Microsoft.EntityFrameworkCore",
                "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Localization_has_no_project_dependencies()
    {
        var result = Types.InAssembly(Localization)
            .ShouldNot()
            .HaveDependencyOnAny(
                "COne.Domain",
                "COne.Application",
                "COne.Infrastructure",
                "COne.Api",
                "COne.Contracts",
                "COne.Web",
                "COne.Desktop")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Desktop_view_models_do_not_reference_avalonia_controls()
    {
        var result = Types.InAssembly(Desktop)
            .That()
            .ResideInNamespace("COne.Desktop.ViewModels")
            .ShouldNot()
            .HaveDependencyOn("Avalonia.Controls")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    private static string Describe(TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
