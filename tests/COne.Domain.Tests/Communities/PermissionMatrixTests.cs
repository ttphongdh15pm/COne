using COne.Domain.Communities;
using static COne.Domain.Communities.CommunityPermission;
using static COne.Domain.Communities.MembershipRole;

namespace COne.Domain.Tests.Communities;

/// <summary>
/// One test per cell of the approved matrix (TS-6.3). The expected table is written out independently of
/// PermissionMatrix on purpose: change it only when the product owner changes TS-6.3.
/// </summary>
public sealed class PermissionMatrixTests
{
    /// <summary>Roles allowed for each permission, for members (channel allows member posts: off).</summary>
    private static readonly Dictionary<CommunityPermission, MembershipRole[]> Expected = new()
    {
        [SeeInDirectory] = [Owner, Moderator, Member, Guest],
        [ViewCommunity] = [Owner, Moderator, Member, Guest],
        [JoinDirectly] = [],
        [RequestToJoin] = [],
        [EditCommunity] = [Owner],
        [ManageChannels] = [Owner, Moderator],
        [ManageMembers] = [Owner, Moderator],
        [ChangeRoles] = [Owner],
        [Leave] = [Owner, Moderator, Member, Guest],
        [ReadPosts] = [Owner, Moderator, Member, Guest],
        [ConfirmRead] = [Owner, Moderator, Member, Guest],
        [CreatePost] = [Owner, Moderator],
        [MarkImportant] = [Owner, Moderator],
        [MarkUrgent] = [Owner, Moderator],
        [PinPost] = [Owner, Moderator],
        [SchedulePost] = [Owner, Moderator],
        [EditAnyPost] = [Owner, Moderator],
        [DeleteAnyPost] = [Owner, Moderator],
        [ViewReadStatsAny] = [Owner, Moderator],
        [Comment] = [Owner, Moderator, Member],
        [React] = [Owner, Moderator, Member],
        [DeleteAnyComment] = [Owner, Moderator],
        [ReportContent] = [Owner, Moderator, Member, Guest],
        [HandleReports] = [Owner, Moderator],
        [ViewDocuments] = [Owner, Moderator, Member, Guest],
        [UploadDocuments] = [Owner, Moderator, Member],
        [ManageFolders] = [Owner, Moderator],
        [DeleteAnyDocument] = [Owner, Moderator],
        [CreateShareLinks] = [Owner, Moderator],
        [ViewEvents] = [Owner, Moderator, Member, Guest],
        [Rsvp] = [Owner, Moderator, Member, Guest],
        [ManageEvents] = [Owner, Moderator],
    };

    public static TheoryData<CommunityPermission, MembershipRole> AllCells()
    {
        var data = new TheoryData<CommunityPermission, MembershipRole>();
        foreach (var permission in Enum.GetValues<CommunityPermission>())
        {
            foreach (var role in Enum.GetValues<MembershipRole>())
            {
                data.Add(permission, role);
            }
        }

        return data;
    }

    [Fact]
    public void Expected_table_covers_every_permission()
    {
        Enum.GetValues<CommunityPermission>().ShouldAllBe(p => Expected.ContainsKey(p));
    }

    [Theory]
    [MemberData(nameof(AllCells))]
    public void Member_roles_match_the_approved_matrix(CommunityPermission permission, MembershipRole role)
    {
        var expected = Expected[permission].Contains(role);

        PermissionMatrix.Allows(role, permission, CommunityVisibility.Private).ShouldBe(expected, $"{role} / {permission}");
    }

    [Theory]
    [InlineData(CommunityVisibility.Public, true, true, true, false)]
    [InlineData(CommunityVisibility.Private, true, false, false, true)]
    [InlineData(CommunityVisibility.InviteOnly, false, false, false, false)]
    public void Non_members_depend_on_visibility(CommunityVisibility visibility, bool see, bool view, bool join, bool request)
    {
        PermissionMatrix.Allows(null, SeeInDirectory, visibility).ShouldBe(see);
        PermissionMatrix.Allows(null, ViewCommunity, visibility).ShouldBe(view);
        PermissionMatrix.Allows(null, JoinDirectly, visibility).ShouldBe(join);
        PermissionMatrix.Allows(null, RequestToJoin, visibility).ShouldBe(request);
    }

    [Theory]
    [InlineData(CommunityVisibility.Public)]
    [InlineData(CommunityVisibility.Private)]
    public void Non_members_cannot_do_anything_else(CommunityVisibility visibility)
    {
        var others = Enum.GetValues<CommunityPermission>().Except([SeeInDirectory, ViewCommunity, JoinDirectly, RequestToJoin]);

        others.ShouldAllBe(p => !PermissionMatrix.Allows(null, p, visibility, true));
    }

    [Theory]
    [InlineData(CreatePost)]
    [InlineData(MarkImportant)]
    public void Members_post_only_where_the_channel_allows_it(CommunityPermission permission)
    {
        PermissionMatrix.Allows(Member, permission, CommunityVisibility.Private, channelAllowsMembersToPost: false).ShouldBeFalse();
        PermissionMatrix.Allows(Member, permission, CommunityVisibility.Private, channelAllowsMembersToPost: true).ShouldBeTrue();
    }

    [Fact]
    public void Channel_flag_never_lets_members_mark_urgent_or_guests_post()
    {
        PermissionMatrix.Allows(Member, MarkUrgent, CommunityVisibility.Private, channelAllowsMembersToPost: true).ShouldBeFalse();
        PermissionMatrix.Allows(Guest, CreatePost, CommunityVisibility.Private, channelAllowsMembersToPost: true).ShouldBeFalse();
    }

    [Theory]
    [InlineData(Owner, Owner, true)]
    [InlineData(Owner, Moderator, true)]
    [InlineData(Owner, Member, true)]
    [InlineData(Owner, Guest, true)]
    [InlineData(Moderator, Owner, false)]
    [InlineData(Moderator, Moderator, false)]
    [InlineData(Moderator, Member, true)]
    [InlineData(Moderator, Guest, true)]
    [InlineData(Member, Guest, false)]
    [InlineData(Guest, Guest, false)]
    public void Who_can_remove_whom(MembershipRole actor, MembershipRole target, bool allowed)
    {
        PermissionMatrix.CanRemoveMember(actor, target).ShouldBe(allowed);
    }

    [Fact]
    public void Owner_can_switch_member_posting_on_a_channel()
    {
        var channel = Channel.Create(Guid.CreateVersion7(), "Announcements", false, false, 0, new DateTimeOffset(2026, 11, 28, 0, 0, 0, TimeSpan.Zero));

        channel.SetMembersCanPost(true);

        channel.MembersCanPost.ShouldBeTrue();
        PermissionMatrix.Allows(Owner, ManageChannels, CommunityVisibility.Private).ShouldBeTrue();
    }
}
