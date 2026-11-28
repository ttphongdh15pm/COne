using System.Xml.Linq;

namespace COne.Localization.Tests;

/// <summary>Reads the translation files straight from the repository.</summary>
public static class ResxFiles
{
    public static string Directory { get; } = Path.Combine(FindRepositoryRoot(), "src", "COne.Localization", "Resources");

    public static string NeutralFile => Path.Combine(Directory, "Strings.resx");

    public static IEnumerable<string> TranslationFiles =>
        System.IO.Directory.GetFiles(Directory, "Strings.*.resx");

    public static Dictionary<string, string> Read(string path)
    {
        var root = XDocument.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        return root.Elements("data").ToDictionary(
            d => (string?)d.Attribute("name") ?? throw new InvalidDataException($"{path} has a <data> element without a name."),
            d => (string?)d.Element("value") ?? string.Empty);
    }

    public static Dictionary<string, string> ReadLanguage(string code) =>
        Read(Path.Combine(Directory, $"Strings.{code}.resx"));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "COne.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("COne.slnx not found above the test output folder.");
    }
}
