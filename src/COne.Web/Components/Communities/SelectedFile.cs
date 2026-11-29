namespace COne.Web.Components.Communities;

/// <summary>What the browser reports about the picked file (wwwroot/js/cone-upload.js).</summary>
public sealed record SelectedFile(string Name, long Size, string Type);
