using COne.Domain.Common;

namespace COne.Domain.Communities;

public sealed class Community : Entity
{
    public const int MaxNameLength = 120;
    public const int MaxSlugLength = 120;
    public const int MaxDescriptionLength = 2000;

    private Community()
    {
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Unique, URL-safe identifier.</summary>
    public string Slug { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public CommunityVisibility Visibility { get; private set; }

    public bool IsArchived { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Community Create(
        string name, string slug, string? description, CommunityVisibility visibility, Guid createdBy, DateTimeOffset now) => new()
        {
            Name = Guard.Text(name, MaxNameLength, nameof(name)),
            Slug = Guard.Text(slug, MaxSlugLength, nameof(slug)).ToLowerInvariant(),
            Description = Guard.OptionalText(description, MaxDescriptionLength, nameof(description)),
            Visibility = visibility,
            CreatedBy = Guard.NotEmpty(createdBy, nameof(createdBy)),
            CreatedAt = Guard.Utc(now, nameof(now)),
            UpdatedAt = now,
        };
}
