namespace COne.Domain.Communities;

/// <summary>
/// The approved permission matrix (TS-6.3, CT-011). Pure rules: callers resolve the user's active role first
/// (an expired guest is a non-member) and handle system admins, who may do everything.
/// </summary>
public static class PermissionMatrix
{
    private static readonly CommunityPermission[] GuestGrants =
    [
        CommunityPermission.SeeInDirectory,
        CommunityPermission.ViewCommunity,
        CommunityPermission.Leave,
        CommunityPermission.ReadPosts,
        CommunityPermission.ConfirmRead,
        CommunityPermission.ReportContent,
        CommunityPermission.ViewDocuments,
        CommunityPermission.ViewEvents,
        CommunityPermission.Rsvp,
    ];

    private static readonly CommunityPermission[] MemberGrants =
    [
        .. GuestGrants,
        CommunityPermission.Comment,
        CommunityPermission.React,
        CommunityPermission.UploadDocuments,
    ];

    private static readonly CommunityPermission[] ModeratorGrants =
    [
        .. MemberGrants,
        CommunityPermission.ManageChannels,
        CommunityPermission.ManageMembers,
        CommunityPermission.CreatePost,
        CommunityPermission.MarkImportant,
        CommunityPermission.MarkUrgent,
        CommunityPermission.PinPost,
        CommunityPermission.SchedulePost,
        CommunityPermission.EditAnyPost,
        CommunityPermission.DeleteAnyPost,
        CommunityPermission.ViewReadStatsAny,
        CommunityPermission.DeleteAnyComment,
        CommunityPermission.HandleReports,
        CommunityPermission.ManageFolders,
        CommunityPermission.DeleteAnyDocument,
        CommunityPermission.CreateShareLinks,
        CommunityPermission.ManageEvents,
    ];

    private static readonly CommunityPermission[] OwnerGrants =
    [
        .. ModeratorGrants,
        CommunityPermission.EditCommunity,
        CommunityPermission.ChangeRoles,
    ];

    private static readonly Dictionary<MembershipRole, HashSet<CommunityPermission>> Grants = new()
    {
        [MembershipRole.Guest] = [.. GuestGrants],
        [MembershipRole.Member] = [.. MemberGrants],
        [MembershipRole.Moderator] = [.. ModeratorGrants],
        [MembershipRole.Owner] = [.. OwnerGrants],
    };

    /// <param name="role">The user's active role, or null for a non-member.</param>
    /// <param name="permission">The action.</param>
    /// <param name="visibility">The community's visibility; decides what non-members may do.</param>
    /// <param name="channelAllowsMembersToPost">The channel's "members can post" flag, for posting actions.</param>
    public static bool Allows(MembershipRole? role, CommunityPermission permission, CommunityVisibility visibility, bool channelAllowsMembersToPost = false)
    {
        if (role is not { } member)
        {
            return permission switch
            {
                CommunityPermission.SeeInDirectory => visibility != CommunityVisibility.InviteOnly,
                CommunityPermission.ViewCommunity or CommunityPermission.JoinDirectly => visibility == CommunityVisibility.Public,
                CommunityPermission.RequestToJoin => visibility == CommunityVisibility.Private,
                _ => false,
            };
        }

        // Members may post (and mark as important) only where the channel allows it.
        if (member == MembershipRole.Member && permission is CommunityPermission.CreatePost or CommunityPermission.MarkImportant)
        {
            return channelAllowsMembersToPost;
        }

        return Grants[member].Contains(permission);
    }

    /// <summary>
    /// Which role an inviter may give (CT-022): owners any role, moderators members and guests only.
    /// Changing an existing member's role needs ChangeRoles (owners).
    /// </summary>
    public static bool CanAssignRole(MembershipRole actor, MembershipRole role) =>
        actor == MembershipRole.Owner
        || (actor == MembershipRole.Moderator && role is MembershipRole.Member or MembershipRole.Guest);

    /// <summary>Owners remove anyone; moderators remove members and guests only.</summary>
    public static bool CanRemoveMember(MembershipRole actor, MembershipRole target) =>
        actor == MembershipRole.Owner
        || (actor == MembershipRole.Moderator && target is MembershipRole.Member or MembershipRole.Guest);
}
