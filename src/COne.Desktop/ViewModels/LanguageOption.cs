namespace COne.Desktop.ViewModels;

/// <summary>A language the user can pick. NativeName is shown in its own language ("English", not "Anh").</summary>
public sealed record LanguageOption(string Code, string NativeName);
