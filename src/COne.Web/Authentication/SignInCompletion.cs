using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Contracts.Users;

namespace COne.Web.Authentication;

public enum SignInStatus
{
    Ok = 0,
    DomainNotAllowed = 1,
    ApiUnavailable = 2,

    /// <summary>An admin locked the account (CT-013).</summary>
    AccountLocked = 3,
}

/// <param name="IsSystemAdmin">Holds the Admin role: the user menu links to the administration page (CT-013).</param>
public sealed record SignInOutcome(SignInStatus Status, string? Locale, bool IsSystemAdmin = false);

/// <summary>
/// Runs right after Keycloak signs the user in: calls GET /api/me, which creates the user on first sign-in and
/// enforces the allowed email domains (CT-010). The user's saved language is returned to set the culture cookie.
/// </summary>
public sealed partial class SignInCompletion(IHttpClientFactory httpClientFactory, ILogger<SignInCompletion> logger)
{
    public const string HttpClientName = "cone-api";

    /// <summary>The Api's problem type for a locked account (CT-013).</summary>
    public const string AccountLockedType = "https://cone/errors/account-locked";

    public async Task<SignInOutcome> CompleteAsync(string accessToken, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("api/me", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return new SignInOutcome(
                    body.Contains(AccountLockedType, StringComparison.Ordinal) ? SignInStatus.AccountLocked : SignInStatus.DomainNotAllowed, null);
            }

            if (!response.IsSuccessStatusCode)
            {
                LogApiError(logger, (int)response.StatusCode);
                return new SignInOutcome(SignInStatus.ApiUnavailable, null);
            }

            var me = await response.Content.ReadFromJsonAsync<MeResponse>(cancellationToken).ConfigureAwait(false);
            return new SignInOutcome(SignInStatus.Ok, me?.Locale, me?.IsSystemAdmin == true);
        }
        catch (HttpRequestException exception)
        {
            LogApiUnreachable(logger, exception);
            return new SignInOutcome(SignInStatus.ApiUnavailable, null);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Api returned {StatusCode} while completing sign-in")]
    private static partial void LogApiError(ILogger logger, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Api unreachable while completing sign-in")]
    private static partial void LogApiUnreachable(ILogger logger, Exception exception);
}
