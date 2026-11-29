using COne.Domain.Common;

namespace COne.Domain.Communities;

public sealed class Community : Entity
{
    public const int MaxNameLength = 120;
    public const int MaxSlugLength = 120;
    public const int MaxDescriptionLength = 2000;
    public const int MaxCoverImageKeyLength = 512;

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

    /// <summary>Storage key of the cover image (CT-020, CT-005), or null.</summary>
    public string? CoverImageKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Owner edits name, description and visibility (CT-020).</summary>
    public void Update(string name, string? description, CommunityVisibility visibility, DateTimeOffset now)
    {
        Name = Guard.Text(name, MaxNameLength, nameof(name));
        Description = Guard.OptionalText(description, MaxDescriptionLength, nameof(description));
        Visibility = visibility;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    /// <summary>Sets or clears the cover image; returns the previous key so the caller can delete that file.</summary>
    public string? SetCoverImage(string? key, DateTimeOffset now)
    {
        var previous = CoverImageKey;
        CoverImageKey = Guard.OptionalText(key, MaxCoverImageKeyLength, nameof(key));
        UpdatedAt = Guard.Utc(now, nameof(now));
        return previous;
    }

    /// <summary>Archived communities disappear from the directory and stay readable for their members.</summary>
    public void Archive(DateTimeOffset now)
    {
        IsArchived = true;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    public void Restore(DateTimeOffset now)
    {
        IsArchived = false;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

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
