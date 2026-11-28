namespace COne.Domain.Communities;

/// <summary>Actions checked inside a community (TS-6.3). "Any" means content created by someone else.</summary>
public enum CommunityPermission
{
    // Community
    SeeInDirectory = 0,
    ViewCommunity,
    JoinDirectly,
    RequestToJoin,
    EditCommunity,
    ManageChannels,
    ManageMembers,
    ChangeRoles,
    Leave,

    // Announcements
    ReadPosts,
    ConfirmRead,
    CreatePost,
    MarkImportant,
    MarkUrgent,
    PinPost,
    SchedulePost,
    EditAnyPost,
    DeleteAnyPost,
    ViewReadStatsAny,

    // Interaction
    Comment,
    React,
    DeleteAnyComment,
    ReportContent,
    HandleReports,

    // Documents
    ViewDocuments,
    UploadDocuments,
    ManageFolders,
    DeleteAnyDocument,
    CreateShareLinks,

    // Calendar
    ViewEvents,
    Rsvp,
    ManageEvents,
}
