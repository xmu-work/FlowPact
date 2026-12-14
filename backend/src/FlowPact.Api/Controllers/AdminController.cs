using System.Globalization;
using FlowPact.Api.Security;
using FlowPact.Application.Administration;
using FlowPact.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowPact.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize]
public sealed class AdminUsersController(AdministrationService administration) : ControllerBase
{
    [HttpGet("users")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<ActionResult<ManagedUserPageView>> ListUsers(
        [FromQuery] string? search,
        [FromQuery] string? role,
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.ListUsersAsync(
            search,
            role,
            status,
            page ?? 1,
            pageSize ?? 20,
            cancellationToken));
    }

    [HttpGet("users/{id:guid}")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<ActionResult<ManagedUserView>> GetUser(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.GetUserAsync(id, cancellationToken));
    }

    [HttpPost("users")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<ActionResult<ManagedUserView>> CreateUser(
        CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await administration.CreateUserAsync(
            User.GetAuthenticatedSession(),
            request.Username,
            request.DisplayName,
            request.Password,
            request.Role,
            cancellationToken);
        return Created($"/api/admin/users/{result.Id}", result);
    }

    [HttpPut("users/{id:guid}/status")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        UpdateStatusRequest request,
        CancellationToken cancellationToken)
    {
        await administration.UpdateUserStatusAsync(
            User.GetAuthenticatedSession(),
            id,
            request.Status,
            cancellationToken);
        return NoContent();
    }

    [HttpPost("users/{id:guid}/reset-password")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<IActionResult> ResetPassword(
        Guid id,
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await administration.ResetPasswordAsync(
            User.GetAuthenticatedSession(),
            id,
            request.NewPassword,
            cancellationToken);
        return NoContent();
    }

    [HttpGet("roles")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<ActionResult<IReadOnlyList<RoleView>>> ListRoles(
        CancellationToken cancellationToken)
    {
        return Ok(await administration.ListRolesAsync(cancellationToken));
    }

    [HttpPut("roles/{roleCode}/permissions")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<ActionResult<RoleView>> UpdateRolePermissions(
        string roleCode,
        UpdateRolePermissionsRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.UpdateRolePermissionsAsync(
            User.GetAuthenticatedSession(),
            roleCode,
            request.Permissions,
            cancellationToken));
    }

    [HttpPut("users/{id:guid}/role")]
    [Authorize(Policy = "Permission:admin.user_manage")]
    public async Task<ActionResult<ManagedUserView>> AssignRole(
        Guid id,
        AssignRoleRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.AssignRoleAsync(
            User.GetAuthenticatedSession(),
            id,
            request.Role,
            cancellationToken));
    }

    [HttpGet("logs")]
    [Authorize(Policy = "Permission:admin.log_view")]
    public async Task<ActionResult<AuditLogPageView>> ListLogs(
        [FromQuery] string? actor,
        [FromQuery] string? objectType,
        [FromQuery] string? objectId,
        [FromQuery] string? action,
        [FromQuery] string? search,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.ListAuditLogsAsync(
            new AuditLogQuery(
                actor,
                objectType,
                objectId,
                action,
                search,
                ParseDateTime(from, "from"),
                ParseDateTime(to, "to"),
                page ?? 1,
                pageSize ?? 20),
            cancellationToken));
    }

    [HttpGet("diagrams")]
    [Authorize(Policy = "Permission:admin.metadata_view")]
    public async Task<ActionResult<AdminDiagramPageView>> ListDiagrams(
        [FromQuery] string? search,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.ListAdminDiagramsAsync(
            search,
            page ?? 1,
            pageSize ?? 20,
            cancellationToken));
    }

    private static DateTimeOffset? ParseDateTime(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var parsed))
        {
            return parsed;
        }

        throw new ValidationFailedException($"{field} 时间格式无效。");
    }

    public sealed record CreateUserRequest(
        string? Username,
        string? DisplayName,
        string? Password,
        string? Role);

    public sealed record UpdateStatusRequest(string? Status);

    public sealed record ResetPasswordRequest(string? NewPassword);

    public sealed record UpdateRolePermissionsRequest(
        IReadOnlyCollection<string>? Permissions);

    public sealed record AssignRoleRequest(string? Role);
}
