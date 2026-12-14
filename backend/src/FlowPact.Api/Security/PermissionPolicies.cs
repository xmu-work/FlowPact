using FlowPact.Application.Security;
using Microsoft.AspNetCore.Authorization;

namespace FlowPact.Api.Security;

public static class PermissionPolicies
{
    public const string DiagramEdit = "Diagram.Edit";
    public const string PermissionClaimType = "permission";

    public static string ForPermission(string permissionCode)
    {
        return $"Permission:{permissionCode}";
    }

    public static void Configure(AuthorizationOptions options)
    {
        foreach (var permission in FlowPactPermissions.All)
        {
            options.AddPolicy(
                ForPermission(permission),
                policy => policy
                    .RequireAuthenticatedUser()
                    .RequireClaim(PermissionClaimType, permission));
        }

        options.AddPolicy(
            DiagramEdit,
            policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context =>
                    context.User.HasClaim(
                        PermissionClaimType,
                        FlowPactPermissions.EditOwn)
                    || context.User.HasClaim(
                        PermissionClaimType,
                        FlowPactPermissions.EditShared)));
    }
}
