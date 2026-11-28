namespace COne.Domain.Communities;

/// <summary>Role inside one community (URS 1.2). The system Admin role lives in Keycloak.</summary>
public enum MembershipRole
{
    Guest = 0,
    Member = 1,
    Moderator = 2,
    Owner = 3,
}
