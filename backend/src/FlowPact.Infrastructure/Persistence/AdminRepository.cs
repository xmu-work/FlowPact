using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FlowPact.Infrastructure.Persistence;

public sealed class AdminRepository(FlowPactDbContext dbContext) : IAdminRepository
{
    public async Task<AdminUserPage> ListUsersAsync(
        string? search,
        string? role,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query =
            from user in dbContext.Users.AsNoTracking()
            join userRole in dbContext.UserRoles.AsNoTracking()
                on user.Id equals userRole.UserId
            select new
            {
                user,
                Role = userRole.RoleCode
            };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim();
            query = query.Where(item =>
                item.user.Username.Contains(value)
                || item.user.DisplayName.Contains(value));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(item => item.Role == role);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var statusValue = Enum.Parse<UserStatus>(status);
            query = query.Where(item => item.user.Status == statusValue);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(item => item.user.Username)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new AdminUserPage(
            rows.Select(row => new AdminUserRecord(
                row.user.Id,
                row.user.Username,
                row.user.DisplayName,
                row.Role,
                row.user.Status,
                row.user.CreatedAt,
                row.user.UpdatedAt)).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task<AdminUserRecord?> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var row = await (
                from user in dbContext.Users.AsNoTracking()
                join userRole in dbContext.UserRoles.AsNoTracking()
                    on user.Id equals userRole.UserId
                where user.Id == userId
                select new
                {
                    user,
                    Role = userRole.RoleCode
                })
            .SingleOrDefaultAsync(cancellationToken);
        return row is null
            ? null
            : new AdminUserRecord(
                row.user.Id,
                row.user.Username,
                row.user.DisplayName,
                row.Role,
                row.user.Status,
                row.user.CreatedAt,
                row.user.UpdatedAt);
    }

    public Task<User?> GetTrackedUserEntityAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return dbContext.Users.SingleOrDefaultAsync(
            user => user.Id == userId,
            cancellationToken);
    }

    public Task<bool> UsernameExistsAsync(
        string username,
        CancellationToken cancellationToken)
    {
        return dbContext.Users
            .AsNoTracking()
            .AnyAsync(user => user.Username == username, cancellationToken);
    }

    public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken)
    {
        return (
            from user in dbContext.Users.AsNoTracking()
            join userRole in dbContext.UserRoles.AsNoTracking()
                on user.Id equals userRole.UserId
            where user.Status == UserStatus.Active && userRole.RoleCode == "Admin"
            select user.Id).CountAsync(cancellationToken);
    }

    public Task AddUserAsync(
        User user,
        UserRole userRole,
        CancellationToken cancellationToken)
    {
        dbContext.Users.Add(user);
        dbContext.UserRoles.Add(userRole);
        return Task.CompletedTask;
    }

    public Task<UserRole?> GetTrackedUserRoleAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return dbContext.UserRoles.SingleOrDefaultAsync(
            item => item.UserId == userId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<AdminRoleRecord>> ListRolesAsync(
        CancellationToken cancellationToken)
    {
        var roles = await dbContext.Roles
            .AsNoTracking()
            .OrderBy(role => role.Code)
            .ToListAsync(cancellationToken);
        var permissions = await dbContext.RolePermissions
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return roles
            .Select(role => new AdminRoleRecord(
                role.Code,
                role.Name,
                permissions
                    .Where(item => item.RoleCode == role.Code)
                    .Select(item => item.PermissionCode)
                    .Order()
                    .ToList()))
            .ToList();
    }

    public async Task<IReadOnlyList<RolePermission>> ListTrackedRolePermissionsAsync(
        string roleCode,
        CancellationToken cancellationToken)
    {
        return await dbContext.RolePermissions
            .Where(item => item.RoleCode == roleCode)
            .ToListAsync(cancellationToken);
    }

    public void RemoveRolePermissions(IEnumerable<RolePermission> permissions)
    {
        dbContext.RolePermissions.RemoveRange(permissions);
    }

    public void AddRolePermissions(IEnumerable<RolePermission> permissions)
    {
        dbContext.RolePermissions.AddRange(permissions);
    }

    public async Task<AuditLogPage> ListAuditLogsAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        var query =
            from log in dbContext.AuditLogs.AsNoTracking()
            join actor in dbContext.Users.AsNoTracking()
                on log.ActorUserId equals (Guid?)actor.Id into actorJoin
            from actor in actorJoin.DefaultIfEmpty()
            select new
            {
                log,
                ActorUsername = actor == null ? null : actor.Username,
                ActorDisplayName = actor == null ? null : actor.DisplayName
            };
        if (!string.IsNullOrWhiteSpace(filter.Actor))
        {
            var actor = filter.Actor.Trim();
            if (Guid.TryParse(actor, out var actorId))
            {
                query = query.Where(item =>
                    item.log.ActorUserId == actorId
                    || (item.ActorUsername != null && item.ActorUsername.Contains(actor))
                    || (item.ActorDisplayName != null
                        && item.ActorDisplayName.Contains(actor)));
            }
            else
            {
                query = query.Where(item =>
                    (item.ActorUsername != null
                        && item.ActorUsername.ToLower().Contains(actor.ToLower()))
                    || (item.ActorDisplayName != null
                        && item.ActorDisplayName.ToLower().Contains(actor.ToLower())));
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.ObjectType))
        {
            query = query.Where(item => item.log.ObjectType == filter.ObjectType);
        }

        if (!string.IsNullOrWhiteSpace(filter.ObjectId))
        {
            query = query.Where(item => item.log.ObjectId == filter.ObjectId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            query = query.Where(item => item.log.Action == filter.Action);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(item =>
                item.log.Action.Contains(search)
                || item.log.ObjectType.Contains(search)
                || (item.log.ObjectId != null && item.log.ObjectId.Contains(search))
                || (item.log.Detail != null && item.log.Detail.Contains(search)));
        }

        if (filter.From is not null)
        {
            query = query.Where(item => item.log.CreatedAt >= filter.From);
        }

        if (filter.To is not null)
        {
            query = query.Where(item => item.log.CreatedAt < filter.To);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.log.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);
        return new AuditLogPage(
            rows.Select(row => new AuditLogRecord(
                row.log.Id,
                row.log.ActorUserId,
                row.ActorUsername,
                row.ActorDisplayName,
                row.log.Action,
                row.log.ObjectType,
                row.log.ObjectId,
                row.log.Detail,
                row.log.CreatedAt)).ToList(),
            filter.Page,
            filter.PageSize,
            total);
    }

    public async Task<AdminDiagramPage> ListDiagramsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query =
            from diagram in dbContext.Diagrams.AsNoTracking()
            join owner in dbContext.Users.AsNoTracking()
                on diagram.OwnerId equals owner.Id
            select new
            {
                diagram,
                OwnerName = owner.DisplayName
            };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim();
            query = query.Where(item =>
                item.diagram.Title.Contains(value)
                || item.OwnerName.Contains(value));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.diagram.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new AdminDiagramPage(
            rows.Select(row => new AdminDiagramRecord(
                row.diagram.Id,
                row.diagram.Title,
                row.diagram.OwnerId,
                row.OwnerName,
                row.diagram.ContentSizeBytes,
                row.diagram.Status.ToString(),
                row.diagram.CreatedAt,
                row.diagram.UpdatedAt)).ToList(),
            page,
            pageSize,
            total);
    }
}
