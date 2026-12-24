using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Portal.TestSupport.Users;

// Signs in the test user that the request header names; no header means no user.
internal sealed class TestSignIn(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string Header = "X-Test-User";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var id = Request.Headers[Header].ToString();
        if (id.Length == 0)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var user = TestUsers.All.Single(user => user.Id == id);
        return Task.FromResult(
            AuthenticateResult.Success(new AuthenticationTicket(PrincipalOf(user), SchemeName))
        );
    }

    // The only place that makes claims for a test user.
    private static ClaimsPrincipal PrincipalOf(TestUser user) =>
        new(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user.Id),
                    new Claim(ClaimTypes.Role, user.Role),
                ],
                SchemeName
            )
        );
}
