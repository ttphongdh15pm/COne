using COne.Application.Users;

namespace COne.Application.Tests.Users;

public sealed class EmailDomainPolicyTests
{
    private static readonly EmailDomainPolicy Policy = new(["tma.com.vn"]);

    [Theory]
    [InlineData("an.nguyen@tma.com.vn")]
    [InlineData("AN.NGUYEN@TMA.COM.VN")]
    public void Allows_configured_domain_case_insensitively(string email)
    {
        Policy.Allows(email).ShouldBeTrue();
    }

    [Theory]
    [InlineData("someone@gmail.com")]
    [InlineData("someone@mail.tma.com.vn")]
    [InlineData("someone@tma.com.vn.evil.example")]
    [InlineData("tma.com.vn")]
    [InlineData("@tma.com.vn")]
    [InlineData("someone@")]
    [InlineData("")]
    public void Rejects_other_domains_and_malformed_emails(string email)
    {
        Policy.Allows(email).ShouldBeFalse();
    }

    [Fact]
    public void Several_domains_can_be_configured_with_or_without_at_sign()
    {
        var policy = new EmailDomainPolicy(["tma.com.vn", "@partner.example"]);

        policy.Allows("a@partner.example").ShouldBeTrue();
        policy.Domains.Count.ShouldBe(2);
    }

    [Fact]
    public void At_least_one_domain_is_required()
    {
        Should.Throw<ArgumentException>(() => new EmailDomainPolicy([" "]));
    }
}
