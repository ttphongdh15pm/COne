using COne.Domain.Common;

namespace COne.Domain.Announcements;

/// <summary>
/// Example aggregate that shows the conventions: private setters, a factory method that enforces
/// invariants, and rules taken from the URS. Extend it in CT-030 / CT-033.
/// </summary>
public sealed class Announcement : Entity
{
    public const int MaxTitleLength = 200;

    private Announcement()
    {
    }

    public string Title { get; private set; } = string.Empty;

    public Importance Importance { get; private set; }

    public bool RequiresReadConfirmation { get; private set; }

    public static Announcement Create(string title, Importance importance, bool requiresReadConfirmation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var trimmed = title.Trim();
        if (trimmed.Length > MaxTitleLength)
        {
            throw new ArgumentException($"Title must be at most {MaxTitleLength} characters.", nameof(title));
        }

        return new Announcement
        {
            Title = trimmed,
            Importance = importance,

            // FR-26: urgent announcements always require read confirmation.
            RequiresReadConfirmation = requiresReadConfirmation || importance == Importance.Urgent,
        };
    }
}
