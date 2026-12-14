using System.Security.Claims;
using System.Text.Encodings.Web;
using FlowPact.Api.Errors;
using FlowPact.Application.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using ApplicationAuthenticationService = FlowPact.Application.Authentication.AuthenticationService;

namespace FlowPact.Api.Security;

public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ApplicationAuthenticationService authentication)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "FlowPactSession";
    public const string CookieName = "flowpact_session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out var token)
            || string.IsNullOrWhiteSpace(token))
        {
            return AuthenticateResult.NoResult();
        }

        var session = await authentication.AuthenticateAsync(token, Context.RequestAborted);
        if (session is null)
        {
            return AuthenticateResult.Fail("会话无效或已过期。");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
            new(ClaimTypes.Name, session.Username),
            new(ClaimTypes.Role, session.Role),
            new(ClaimsPrincipalExtensions.DisplayNameClaim, session.DisplayName),
            new(ClaimsPrincipalExtensions.SessionIdClaim, session.SessionId.ToString())
        };
        claims.AddRange(session.Permissions.Select(permission =>
            new Claim(PermissionPolicies.PermissionClaimType, permission)));
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        return ApiProblemDetails.WriteAsync(
            Context,
            StatusCodes.Status401Unauthorized,
            "AUTH_REQUIRED",
            "请先登录后再继续操作。");
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        return ApiProblemDetails.WriteAsync(
            Context,
            StatusCodes.Status403Forbidden,
            "PERMISSION_DENIED",
            "无权执行此操作。");
    }
}
