namespace COne.Application.Communities;

/// <summary>Communities:MaxPerUser (default 5). System admins have no limit (decision 2026-11-28).</summary>
public sealed record CommunityLimits(int MaxPerUser = 5);
