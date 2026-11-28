namespace COne.Application.Users;

/// <summary>
/// Only emails in these domains may sign in (CT-010). Configured by Authentication:AllowedEmailDomains.
/// Matching is exact and case-insensitive: "tma.com.vn" does not allow "mail.tma.com.vn".
/// </summary>
public sealed class EmailDomainPolicy
{
    private readonly HashSet<string> _domains;

    public EmailDomainPolicy(IEnumerable<string> allowedDomains)
    {
        ArgumentNullException.ThrowIfNull(allowedDomains);
        _domains = allowedDomains
            .Select(d => d.Trim().TrimStart('@'))
            .Where(d => d.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (_domains.Count == 0)
        {
            throw new ArgumentException("At least one allowed email domain must be configured.", nameof(allowedDomains));
        }
    }

    public IReadOnlyCollection<string> Domains => _domains;

    public bool Allows(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var at = email.LastIndexOf('@');
        return at > 0 && at < email.Length - 1 && _domains.Contains(email[(at + 1)..].Trim());
    }
}
