using COne.Contracts.Communities;

namespace COne.Web.Components.Communities;

/// <summary>Editable state of the create and settings forms.</summary>
public sealed class CommunityForm
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Visibility { get; set; } = CommunityVisibilities.Private;

    public static IReadOnlyList<string> Visibilities { get; } =
        [CommunityVisibilities.Public, CommunityVisibilities.Private, CommunityVisibilities.InviteOnly];

    public static CommunityForm From(CommunityResponse community)
    {
        ArgumentNullException.ThrowIfNull(community);
        return new CommunityForm { Name = community.Name, Description = community.Description, Visibility = community.Visibility };
    }

    public CreateCommunityRequest ToCreateRequest() => new(Name.Trim(), Description, Visibility);

    public UpdateCommunityRequest ToUpdateRequest() => new(Name.Trim(), Description, Visibility);
}
