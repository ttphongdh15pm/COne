using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace COne.Api.IntegrationTests;

/// <summary>Signs JWTs that the test host trusts instead of Keycloak.</summary>
internal static class TestTokens
{
    public const string Issuer = "https://cone.test/auth/realms/cone";
    public const string Audience = "cone-api";

    public static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("cone-integration-test-signing-key-0123456789"));

    public static string Create(string subject, string email, string name, params string[] realmRoles)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = subject,
            ["email"] = email,
            ["name"] = name,
        };
        if (realmRoles.Length > 0)
        {
            claims["realm_access"] = new Dictionary<string, object> { ["roles"] = realmRoles };
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Expires = TimeProvider.System.GetUtcNow().AddHours(1).UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        });
    }
}
