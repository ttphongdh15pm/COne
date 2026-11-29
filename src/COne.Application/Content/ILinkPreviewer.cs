namespace COne.Application.Content;

/// <summary>Title of a linked page, shown under comments (CT-042). Null when the page cannot or may not be read.</summary>
public interface ILinkPreviewer
{
    Task<string?> GetTitleAsync(Uri url, CancellationToken cancellationToken);
}
