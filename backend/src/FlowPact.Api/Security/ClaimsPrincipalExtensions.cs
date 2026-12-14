using System.Security.Claims;
using FlowPact.Application.Authentication;

namespace FlowPact.Api.Security;

public static class ClaimsPrincipalExtensions
{
    public const string SessionIdClaim = "flowpact:session_id";
    public const string DisplayNameClaim = "flowpact:display_name";

    public static AuthenticatedSession GetAuthenticatedSession(this ClaimsPrincipal principal)
    {
        var sessionId = Guid.Parse(
            principal.FindFirstValue(SessionIdClaim)
            ?? throw new InvalidOperationException("认证主体缺少会话标识。"));
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("认证主体缺少用户标识。"));
        var username =
            principal.FindFirstValue(ClaimTypes.Name)
            ?? throw new InvalidOperationException("认证主体缺少用户名。");
        var displayName =
            principal.FindFirstValue(DisplayNameClaim)
            ?? username;
        var role =
            principal.FindFirstValue(ClaimTypes.Role)
            ?? throw new InvalidOperationException("认证主体缺少角色。");
        var permissions = principal
            .FindAll(PermissionPolicies.PermissionClaimType)
            .Select(claim => claim.Value)
            .Order()
            .ToList();

        return new AuthenticatedSession(
            sessionId,
            userId,
            username,
            displayName,
            role,
            permissions);
    }
}
