using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;
using FlowPact.Application.Security;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Administration;

public sealed class AdministrationService(
    IAdminRepository admin,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLogs)
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> BaselinePermissions =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [FlowPactRoles.Guest] = new HashSet<string>(
                [FlowPactPermissions.ViewShared],
                StringComparer.Ordinal),
            [FlowPactRoles.User] = new HashSet<string>(
                [
                    FlowPactPermissions.Create,
                    FlowPactPermissions.EditOwn,
                    FlowPactPermissions.DeleteOwn,
                    FlowPactPermissions.Share,
                    FlowPactPermissions.Transfer,
                    FlowPactPermissions.Restore,
                    FlowPactPermissions.EditShared
                ],
                StringComparer.Ordinal),
            [FlowPactRoles.Admin] = new HashSet<string>(
                [
                    FlowPactPermissions.Create,
                    FlowPactPermissions.EditOwn,
                    FlowPactPermissions.DeleteOwn,
                    FlowPactPermissions.UserManage,
                    FlowPactPermissions.MetadataView,
                    FlowPactPermissions.LogView
                ],
                StringComparer.Ordinal)
        };

    public async Task<ManagedUserPageView> ListUsersAsync(
        string? search,
        string? role,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        ValidateOptionalRoleFilter(role);
        var normalizedStatus = NormalizeOptionalStatus(status);
        var result = await admin.ListUsersAsync(
            search,
            role,
            normalizedStatus,
            page,
            pageSize,
            cancellationToken);
        return new ManagedUserPageView(
            result.Items.Select(ToUserView).ToList(),
            result.Page,
            result.PageSize,
            result.Total);
    }

    public async Task<ManagedUserView> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return ToUserView(
            await admin.GetUserAsync(userId, cancellationToken)
            ?? throw new ResourceNotFoundException("用户"));
    }

    public async Task<ManagedUserView> CreateUserAsync(
        AuthenticatedSession actor,
        string? username,
        string? displayName,
        string? password,
        string? role,
        CancellationToken cancellationToken)
    {
        var normalizedUsername = ValidateUsername(username);
        var normalizedDisplayName = ValidateDisplayName(displayName);
        PasswordPolicy.Validate(password);
        var normalizedRole = ValidateAccountRole(role);
        if (await admin.UsernameExistsAsync(normalizedUsername, cancellationToken))
        {
            throw new ValidationFailedException("用户名已存在。");
        }

        var now = clock.UtcNow;
        var user = User.Create(
            Guid.CreateVersion7(),
            normalizedUsername,
            normalizedDisplayName,
            passwordHasher.Hash(password!),
            now);
        await admin.AddUserAsync(
            user,
            new UserRole(user.Id, normalizedRole),
            cancellationToken);
        auditLogs.Add(
            actor.UserId,
            "user.create",
            "User",
            user.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["username"] = user.Username,
                ["role"] = normalizedRole
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToUserView(new AdminUserRecord(
            user.Id,
            user.Username,
            user.DisplayName,
            normalizedRole,
            user.Status,
            user.CreatedAt,
            user.UpdatedAt));
    }

    public async Task UpdateUserStatusAsync(
        AuthenticatedSession actor,
        Guid userId,
        string? status,
        CancellationToken cancellationToken)
    {
        var normalizedStatus = ParseStatus(status);
        var record = await admin.GetUserAsync(userId, cancellationToken)
            ?? throw new ResourceNotFoundException("用户");
        if (record.Role == FlowPactRoles.Admin
            && record.Status == UserStatus.Active
            && normalizedStatus == "Disabled"
            && await admin.CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            throw new ValidationFailedException("不能停用最后一个有效的系统管理员。");
        }

        var user = await GetTrackedUserAsync(userId, cancellationToken);
        var now = clock.UtcNow;
        if (normalizedStatus == "Active")
        {
            user.Activate(now);
        }
        else
        {
            user.Disable(now);
            await sessions.RevokeAllSessionsAsync(user.Id, now, cancellationToken);
        }

        auditLogs.Add(
            actor.UserId,
            "user.status.update",
            "User",
            user.Id.ToString(),
            new Dictionary<string, object?> { ["status"] = normalizedStatus });
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ResetPasswordAsync(
        AuthenticatedSession actor,
        Guid userId,
        string? newPassword,
        CancellationToken cancellationToken)
    {
        PasswordPolicy.Validate(newPassword, "newPassword");
        var user = await GetTrackedUserAsync(userId, cancellationToken);
        var now = clock.UtcNow;
        user.ChangePassword(passwordHasher.Hash(newPassword!), now);
        await sessions.RevokeAllSessionsAsync(user.Id, now, cancellationToken);
        auditLogs.Add(
            actor.UserId,
            "user.password.reset",
            "User",
            user.Id.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoleView>> ListRolesAsync(
        CancellationToken cancellationToken)
    {
        var roles = await admin.ListRolesAsync(cancellationToken);
        return roles
            .Select(role => new RoleView(role.Code, role.Name, role.Permissions))
            .ToList();
    }

    public async Task<RoleView> UpdateRolePermissionsAsync(
        AuthenticatedSession actor,
        string roleCode,
        IReadOnlyCollection<string>? permissions,
        CancellationToken cancellationToken)
    {
        if (!BaselinePermissions.TryGetValue(roleCode, out var baseline))
        {
            throw new ResourceNotFoundException("角色");
        }

        var requested = (permissions ?? [])
            .Select(permission => permission.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (requested.Length == 0 && permissions is { Count: > 0 })
        {
            throw new ValidationFailedException("权限点编码不能为空。");
        }

        if (requested.Any(permission =>
                !FlowPactPermissions.All.Contains(permission, StringComparer.Ordinal)))
        {
            throw new ValidationFailedException("包含系统不支持的权限点。");
        }

        if (requested.Any(permission => !baseline.Contains(permission)))
        {
            throw new ValidationFailedException("权限矩阵留空格为需求约束，不能授予该权限。");
        }

        var existing = await admin.ListTrackedRolePermissionsAsync(
            roleCode,
            cancellationToken);
        var requestedSet = requested.ToHashSet(StringComparer.Ordinal);
        admin.RemoveRolePermissions(existing.Where(item =>
            !requestedSet.Contains(item.PermissionCode)));
        var existingSet = existing
            .Select(item => item.PermissionCode)
            .ToHashSet(StringComparer.Ordinal);
        admin.AddRolePermissions(requested
            .Where(permission => !existingSet.Contains(permission))
            .Select(permission => new RolePermission(roleCode, permission)));
        auditLogs.Add(
            actor.UserId,
            "role.permissions.update",
            "Role",
            roleCode,
            new Dictionary<string, object?>
            {
                ["permissions"] = string.Join(",", requested)
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var role = (await admin.ListRolesAsync(cancellationToken))
            .Single(item => item.Code == roleCode);
        return new RoleView(role.Code, role.Name, role.Permissions);
    }

    public async Task<ManagedUserView> AssignRoleAsync(
        AuthenticatedSession actor,
        Guid userId,
        string? roleCode,
        CancellationToken cancellationToken)
    {
        var normalizedRole = ValidateAccountRole(roleCode);
        var record = await admin.GetUserAsync(userId, cancellationToken)
            ?? throw new ResourceNotFoundException("用户");
        if (record.Role == FlowPactRoles.Admin
            && normalizedRole != FlowPactRoles.Admin
            && record.Status == UserStatus.Active
            && await admin.CountActiveAdminsAsync(cancellationToken) <= 1)
        {
            throw new ValidationFailedException("不能降级最后一个有效的系统管理员。");
        }

        var userRole = await admin.GetTrackedUserRoleAsync(userId, cancellationToken)
            ?? throw new ResourceNotFoundException("用户角色");
        userRole.ChangeRole(normalizedRole);
        auditLogs.Add(
            actor.UserId,
            "user.role.update",
            "User",
            userId.ToString(),
            new Dictionary<string, object?>
            {
                ["from"] = record.Role,
                ["to"] = normalizedRole
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToUserView(
            await admin.GetUserAsync(userId, cancellationToken)
            ?? throw new ResourceNotFoundException("用户"));
    }

    public async Task<AuditLogPageView> ListAuditLogsAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        ValidatePage(query.Page, query.PageSize);
        if (query.From is not null
            && query.To is not null
            && query.From >= query.To)
        {
            throw new ValidationFailedException("日志时间范围无效。");
        }

        var result = await admin.ListAuditLogsAsync(
            new AuditLogFilter(
                query.Actor,
                query.ObjectType,
                query.ObjectId,
                query.Action,
                query.Search,
                query.From,
                query.To,
                query.Page,
                query.PageSize),
            cancellationToken);
        return new AuditLogPageView(
            result.Items.Select(item => new AuditLogView(
                item.Id,
                item.ActorUserId,
                item.ActorUsername,
                item.ActorDisplayName,
                item.Action,
                item.ObjectType,
                item.ObjectId,
                item.Detail,
                item.CreatedAt)).ToList(),
            result.Page,
            result.PageSize,
            result.Total);
    }

    public async Task<AdminDiagramPageView> ListAdminDiagramsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        var result = await admin.ListDiagramsAsync(
            search,
            page,
            pageSize,
            cancellationToken);
        return new AdminDiagramPageView(
            result.Items.Select(item => new AdminDiagramView(
                item.Id,
                item.Title,
                item.OwnerId,
                item.OwnerName,
                item.SizeBytes,
                item.Status,
                item.CreatedAt,
                item.UpdatedAt)).ToList(),
            result.Page,
            result.PageSize,
            result.Total);
    }

    private async Task<User> GetTrackedUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var entity = await admin.GetTrackedUserEntityAsync(userId, cancellationToken);
        return entity ?? throw new ResourceNotFoundException("用户");
    }

    private static string ValidateUsername(string? username)
    {
        var value = username?.Trim().ToLowerInvariant() ?? string.Empty;
        if (value.Length is < 3 or > 64
            || value.Any(character =>
                !char.IsAsciiLetterOrDigit(character)
                && character is not ('.' or '_' or '-')))
        {
            throw new ValidationFailedException("用户名应为 3 到 64 位字母、数字或 ._-。");
        }

        return value;
    }

    private static string ValidateDisplayName(string? displayName)
    {
        var value = displayName?.Trim() ?? string.Empty;
        if (value.Length is < 1 or > 100)
        {
            throw new ValidationFailedException("显示名称不能为空且不能超过 100 个字符。");
        }

        return value;
    }

    private static string ValidateAccountRole(string? roleCode)
    {
        var value = roleCode?.Trim() ?? string.Empty;
        if (value is not (FlowPactRoles.User or FlowPactRoles.Admin))
        {
            throw new ValidationFailedException("账号角色只能是 User 或 Admin。");
        }

        return value;
    }

    private static void ValidateOptionalRoleFilter(string? roleCode)
    {
        if (!string.IsNullOrWhiteSpace(roleCode)
            && !BaselinePermissions.ContainsKey(roleCode))
        {
            throw new ValidationFailedException("角色筛选参数无效。");
        }
    }

    private static string? NormalizeOptionalStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        return ParseStatus(status);
    }

    private static string ParseStatus(string? status)
    {
        var value = status?.Trim() ?? string.Empty;
        if (value is not ("Active" or "Disabled"))
        {
            throw new ValidationFailedException("用户状态只能是 Active 或 Disabled。");
        }

        return value;
    }

    private static void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new ValidationFailedException("分页参数无效。");
        }
    }

    private static ManagedUserView ToUserView(AdminUserRecord user)
    {
        return new ManagedUserView(
            user.Id,
            user.Username,
            user.DisplayName,
            user.Role,
            user.Status.ToString(),
            user.CreatedAt,
            user.UpdatedAt);
    }
}
