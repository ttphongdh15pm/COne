using COne.Api.Authorization;
using COne.Application.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace COne.Api.Authentication;

/// <summary>Keycloak JWT validation (TS-6) and the secure-by-default authorization policy.</summary>
public static class AuthenticationSetup
{
    public const string SectionName = "Authentication";

    public static IServiceCollection AddConeAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                if (section["Authority"] is { Length: > 0 } authority)
                {
                    options.Authority = authority;
                }

                options.Audience = section["Audience"];

                // Inside the container network the metadata comes from http://auth:8080, while tokens carry
                // the public issuer; both are configurable (see deploy/compose.yaml).
                if (section["MetadataAddress"] is { Length: > 0 } metadata)
                {
                    options.MetadataAddress = metadata;
                }

                if (section["Issuer"] is { Length: > 0 } issuer)
                {
                    options.TokenValidationParameters.ValidIssuer = issuer;
                }

                options.RequireHttpsMetadata = section.GetValue("RequireHttpsMetadata", true);
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "name";
            });

        // Every endpoint requires a signed-in user unless it opts out with AllowAnonymous (CLAUDE.md).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        var domains = section.GetSection("AllowedEmailDomains").Get<string[]>() ?? [];
        services.AddSingleton(new EmailDomainPolicy(domains));
        services.AddScoped<CurrentUserResolver>();

        return services;
    }
}
