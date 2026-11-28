using COne.Contracts.Communities;

namespace COne.Web.Components.Communities;

/// <summary>
/// What the member pages offer to whom. Display only: the Api enforces the same rules (TS-6.3, CT-022).
/// </summary>
public static class MemberRoles
{
    public static IReadOnlyList<string> All { get; } =
        [MembershipRoles.Owner, MembershipRoles.Moderator, MembershipRoles.Member, MembershipRoles.Guest];

    public static bool CanManageMembers(string? myRole) => myRole is MembershipRoles.Owner or MembershipRoles.Moderator;

    public static bool CanChangeRoles(string? myRole) => myRole is MembershipRoles.Owner;

    /// <summary>Owners invite with any role, moderators as member or guest.</summary>
    public static IReadOnlyList<string> Invitable(string? myRole) => myRole switch
    {
        MembershipRoles.Owner => All,
        MembershipRoles.Moderator => [MembershipRoles.Member, MembershipRoles.Guest],
        _ => [],
    };

    public static bool CanRemove(string? myRole, string targetRole) =>
        myRole is MembershipRoles.Owner
        || (myRole is MembershipRoles.Moderator && targetRole is MembershipRoles.Member or MembershipRoles.Guest);

    /// <summary>Date in the user's time zone (the server may run in UTC).</summary>
    public static DateTime LocalDate(DateTimeOffset value, string? timeZoneId) =>
        TimeZoneInfo.ConvertTime(value, Zone(timeZoneId)).Date;

    /// <summary>A guest keeps access until the end of the chosen day in the user's time zone.</summary>
    public static DateTimeOffset GuestExpiry(DateTime day, string? timeZoneId)
    {
        var zone = Zone(timeZoneId);
        var endOfDay = DateTime.SpecifyKind(day.Date.AddDays(1), DateTimeKind.Unspecified);
        return new DateTimeOffset(endOfDay, zone.GetUtcOffset(endOfDay)).ToUniversalTime();
    }

    private static TimeZoneInfo Zone(string? timeZoneId) =>
        !string.IsNullOrWhiteSpace(timeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var found) ? found : TimeZoneInfo.Utc;
}
