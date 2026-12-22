using System.Security.Claims;
using dpOnDotnet.Auth;
using Xunit;

namespace dpOnDotnet.Tests;

public sealed class AuthPolicyTests
{
    private const string Authority = "https://auth.example.test/auth/v1";
    private const string Subject = "user-123";
    private const string AdminRole = "superadmin";

    [Fact]
    public void AuthorSubjectGrantsAuthorButNotSuperAdmin()
    {
        var options = Options(authorSubjects: [$"{Authority}|{Subject}"]);
        var user = User(Authority, Subject);

        Assert.True(AccessRules.Grants(user, AccessLevel.Author, options));
        Assert.False(AccessRules.Grants(user, AccessLevel.SuperAdmin, options));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SuperAdminRoleGrantsSuperAdminAndAuthorForRepeatedOrJsonArrayClaims(bool jsonArray)
    {
        Claim[] roles = jsonArray
            ? [new Claim("roles", "[\"viewer\",\"superadmin\"]")]
            : [new Claim("roles", "viewer"), new Claim("roles", AdminRole)];
        var options = Options(superAdminRole: AdminRole);
        var user = User(Authority, Subject, roles);

        Assert.True(AccessRules.Grants(user, AccessLevel.SuperAdmin, options));
        Assert.True(AccessRules.Grants(user, AccessLevel.Author, options));
    }

    [Fact]
    public void SubjectOrRoleFromAnotherIssuerGrantsNothing()
    {
        var options = Options(
            superAdminSubjects: [$"{Authority}|{Subject}"],
            superAdminRole: AdminRole);
        var user = User("https://other.example.test/auth/v1", Subject, new Claim("roles", AdminRole));

        Assert.False(AccessRules.Grants(user, AccessLevel.SuperAdmin, options));
        Assert.False(AccessRules.Grants(user, AccessLevel.Author, options));
    }

    [Fact]
    public void EmailAndNameWithoutVerifiedIdentityGrantNothing()
    {
        var options = Options(
            superAdminSubjects: ["admin@example.test"],
            authorSubjects: ["Admin"],
            superAdminRole: AdminRole);
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Email, "admin@example.test"),
                new Claim(ClaimTypes.Name, "Admin"),
                new Claim("email", "admin@example.test"),
                new Claim("roles", AdminRole),
            ],
            "test");
        var user = new ClaimsPrincipal(identity);

        Assert.False(AccessRules.Grants(user, AccessLevel.SuperAdmin, options));
        Assert.False(AccessRules.Grants(user, AccessLevel.Author, options));
    }

    [Theory]
    [InlineData("//evil.example.test")]
    [InlineData("/\\evil.example.test")]
    [InlineData("https://evil.example.test/")]
    public void ReturnUrlOutsideTheSiteFallsBackToHome(string returnUrl)
    {
        Assert.Equal("/", LocalReturnUrl.Resolve(returnUrl));
    }

    private static AuthOptions Options(
        string[]? superAdminSubjects = null,
        string[]? authorSubjects = null,
        string superAdminRole = "") => new()
    {
        Authority = Authority,
        ClientId = "dp-client",
        SuperAdminRole = superAdminRole,
        SuperAdminSubjects = superAdminSubjects ?? [],
        AuthorSubjects = authorSubjects ?? [],
    };

    private static ClaimsPrincipal User(string issuer, string subject, params Claim[] extra)
    {
        var claims = new List<Claim>
        {
            new("iss", issuer),
            new("sub", subject),
        };
        claims.AddRange(extra);
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }
}
