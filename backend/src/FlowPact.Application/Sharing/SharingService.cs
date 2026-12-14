using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;
using FlowPact.Application.Diagrams;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Sharing;

public sealed class SharingService(
    IDiagramRepository diagrams,
    ISharingRepository sharing,
    ISecretTokenService tokens,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLogs)
{
    public async Task<ShareLinkCreatedView> CreateShareLinkAsync(
        AuthenticatedSession user,
        Guid diagramId,
        DateTimeOffset? expiresAt,
        CancellationToken cancellationToken)
    {
        var diagram = await RequireOwnedActiveAsync(
            user.UserId,
            diagramId,
            cancellationToken);
        var now = clock.UtcNow;
        if (expiresAt is not null && expiresAt <= now)
        {
            throw new ValidationFailedException("分享链接有效期必须晚于当前时间。");
        }

        var token = tokens.Generate();
        var link = new ShareLink(
            Guid.CreateVersion7(),
            diagram.Id,
            token.Hash,
            expiresAt,
            user.UserId,
            now);
        await sharing.AddShareLinkAsync(link, cancellationToken);
        auditLogs.Add(
            user.UserId,
            "share.link.create",
            "Diagram",
            diagram.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["linkId"] = link.Id,
                ["hasExpiry"] = expiresAt is not null
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ShareLinkCreatedView(
            link.Id,
            token.Value,
            link.ExpiresAt,
            link.CreatedAt);
    }

    public async Task<DiagramSharingView> GetSharingAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        await RequireOwnedDiagramAsync(user.UserId, diagramId, cancellationToken);
        return await GetSharingViewAsync(diagramId, cancellationToken);
    }

    public async Task RevokeShareLinkAsync(
        AuthenticatedSession user,
        Guid diagramId,
        Guid linkId,
        CancellationToken cancellationToken)
    {
        await RequireOwnedDiagramAsync(user.UserId, diagramId, cancellationToken);
        var link = await sharing.GetTrackedShareLinkAsync(linkId, cancellationToken);
        if (link is null || link.DiagramId != diagramId)
        {
            throw new ResourceNotFoundException("分享链接");
        }

        link.Revoke(clock.UtcNow);
        auditLogs.Add(
            user.UserId,
            "share.link.revoke",
            "Diagram",
            diagramId.ToString(),
            new Dictionary<string, object?> { ["linkId"] = link.Id });
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<SharedDiagramView> GetSharedDiagramAsync(
        string? token,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ResourceNotFoundException("分享链接");
        }

        var link = await sharing.GetShareLinkByHashAsync(
            tokens.Hash(token),
            cancellationToken);
        if (link is null)
        {
            throw new ResourceNotFoundException("分享链接");
        }

        var now = clock.UtcNow;
        if (!link.IsActive(now)
            || !await sharing.RegisterShareAccessAsync(link.Id, now, cancellationToken))
        {
            throw new ShareLinkInactiveException();
        }

        var diagram = await diagrams.GetActiveMetadataAsync(
            link.DiagramId,
            cancellationToken);
        if (diagram is null)
        {
            throw new ShareLinkInactiveException();
        }

        var content = await diagrams.GetContentAsync(diagram.Id, cancellationToken);
        var owner = await diagrams.GetActiveAccessAsync(
            diagram.Id,
            diagram.OwnerId,
            cancellationToken);
        if (content is null || owner is null)
        {
            throw new ShareLinkInactiveException();
        }

        auditLogs.Add(
            actorUserId: null,
            "share.access",
            "Diagram",
            diagram.Id.ToString(),
            new Dictionary<string, object?> { ["linkId"] = link.Id });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SharedDiagramView(
            diagram.Title,
            owner.OwnerName,
            content.Xml,
            diagram.CurrentVersionNo,
            content.UpdatedAt);
    }

    public async Task<IReadOnlyList<CollaboratorView>> ListCollaboratorsAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        await RequireOwnedActiveAsync(user.UserId, diagramId, cancellationToken);
        return ToCollaboratorViews(
            await sharing.ListCollaboratorsAsync(diagramId, cancellationToken));
    }

    public async Task<CollaboratorView> AddCollaboratorAsync(
        AuthenticatedSession user,
        Guid diagramId,
        Guid? targetUserId,
        string? targetUsername,
        string? permissionValue,
        CancellationToken cancellationToken)
    {
        var diagram = await RequireOwnedActiveAsync(
            user.UserId,
            diagramId,
            cancellationToken);
        var permission = ParsePermission(permissionValue);
        var target = await ResolveTargetAsync(targetUserId, targetUsername, cancellationToken);
        target = EnsureCollaboratorTarget(target, diagram.OwnerId);
        var existing = await sharing.GetTrackedCollaboratorAsync(
            diagram.Id,
            target.UserId,
            cancellationToken);
        if (existing is not null)
        {
            throw new ValidationFailedException("该用户已经是此图的协作者。");
        }

        var now = clock.UtcNow;
        var collaborator = new DiagramCollaborator(
            diagram.Id,
            target.UserId,
            permission,
            now);
        await sharing.AddCollaboratorAsync(collaborator, cancellationToken);
        auditLogs.Add(
            user.UserId,
            "collaborator.add",
            "Diagram",
            diagram.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["userId"] = target.UserId,
                ["permission"] = permission.ToString()
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(target, collaborator);
    }

    public async Task<CollaboratorView> UpdateCollaboratorAsync(
        AuthenticatedSession user,
        Guid diagramId,
        Guid targetUserId,
        string? permissionValue,
        CancellationToken cancellationToken)
    {
        await RequireOwnedActiveAsync(user.UserId, diagramId, cancellationToken);
        var permission = ParsePermission(permissionValue);
        var collaborator = await sharing.GetTrackedCollaboratorAsync(
            diagramId,
            targetUserId,
            cancellationToken)
            ?? throw new ResourceNotFoundException("协作者");
        collaborator.ChangePermission(permission, clock.UtcNow);
        auditLogs.Add(
            user.UserId,
            "collaborator.update",
            "Diagram",
            diagramId.ToString(),
            new Dictionary<string, object?>
            {
                ["userId"] = targetUserId,
                ["permission"] = permission.ToString()
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var target = await sharing.GetUserWithRoleAsync(targetUserId, cancellationToken)
            ?? throw new ResourceNotFoundException("用户");
        return ToView(target, collaborator);
    }

    public async Task RemoveCollaboratorAsync(
        AuthenticatedSession user,
        Guid diagramId,
        Guid targetUserId,
        CancellationToken cancellationToken)
    {
        await RequireOwnedActiveAsync(user.UserId, diagramId, cancellationToken);
        var collaborator = await sharing.GetTrackedCollaboratorAsync(
            diagramId,
            targetUserId,
            cancellationToken)
            ?? throw new ResourceNotFoundException("协作者");
        sharing.RemoveCollaborator(collaborator);
        auditLogs.Add(
            user.UserId,
            "collaborator.remove",
            "Diagram",
            diagramId.ToString(),
            new Dictionary<string, object?> { ["userId"] = targetUserId });
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<DiagramDetailView> TransferOwnershipAsync(
        AuthenticatedSession user,
        Guid diagramId,
        Guid? newOwnerId,
        string? newOwnerUsername,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var diagram = await diagrams.LockActiveForUpdateAsync(diagramId, cancellationToken);
        if (diagram is null || diagram.OwnerId != user.UserId)
        {
            throw new ResourceNotFoundException("图");
        }

        var target = await ResolveTargetAsync(
            newOwnerId,
            newOwnerUsername,
            cancellationToken);
        target = EnsureTransferTarget(target, diagram.OwnerId);
        var newOwnerCollaborator = await sharing.GetTrackedCollaboratorAsync(
            diagram.Id,
            target.UserId,
            cancellationToken);
        if (newOwnerCollaborator is not null)
        {
            sharing.RemoveCollaborator(newOwnerCollaborator);
        }

        var now = clock.UtcNow;
        var oldOwnerCollaborator = await sharing.GetTrackedCollaboratorAsync(
            diagram.Id,
            diagram.OwnerId,
            cancellationToken);
        if (oldOwnerCollaborator is null)
        {
            await sharing.AddCollaboratorAsync(
                new DiagramCollaborator(
                    diagram.Id,
                    diagram.OwnerId,
                    CollaboratorPermission.Edit,
                    now),
                cancellationToken);
        }
        else
        {
            oldOwnerCollaborator.ChangePermission(CollaboratorPermission.Edit, now);
        }

        diagram.TransferOwnership(target.UserId, now);
        auditLogs.Add(
            user.UserId,
            "diagram.transfer",
            "Diagram",
            diagram.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["fromUserId"] = user.UserId,
                ["toUserId"] = target.UserId
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DiagramDetailView(
            diagram.Id,
            diagram.Title,
            diagram.OwnerId,
            target.DisplayName,
            null,
            null,
            "Edit",
            diagram.Status.ToString(),
            diagram.ContentSizeBytes,
            diagram.CurrentVersionNo,
            diagram.CreatedAt,
            diagram.UpdatedAt,
            diagram.DeletedAt,
            diagram.PurgeAt,
            false,
            false,
            false,
            false,
            true,
            false,
            true);
    }

    private async Task<Diagram> RequireOwnedActiveAsync(
        Guid userId,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var diagram = await diagrams.GetActiveMetadataAsync(
            diagramId,
            cancellationToken);
        if (diagram is null || diagram.OwnerId != userId)
        {
            throw new ResourceNotFoundException("图");
        }

        return diagram;
    }

    private async Task<Diagram> RequireOwnedDiagramAsync(
        Guid userId,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var diagram = await diagrams.GetTrackedAsync(diagramId, cancellationToken);
        if (diagram is null || diagram.OwnerId != userId)
        {
            throw new ResourceNotFoundException("图");
        }

        return diagram;
    }

    private async Task<DiagramSharingView> GetSharingViewAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var links = await sharing.ListShareLinksAsync(diagramId, cancellationToken);
        var collaborators = await sharing.ListCollaboratorsAsync(diagramId, cancellationToken);
        return new DiagramSharingView(
            links.Select(link => new ShareLinkStatusView(
                link.Id,
                ShareLinkStatus(link, now),
                link.ExpiresAt,
                link.RevokedAt,
                link.AccessCount,
                link.CreatedAt)).ToList(),
            ToCollaboratorViews(collaborators));
    }

    private async Task<UserAccessTarget?> ResolveTargetAsync(
        Guid? userId,
        string? username,
        CancellationToken cancellationToken)
    {
        if (userId is not null)
        {
            return await sharing.GetUserWithRoleAsync(userId.Value, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(username))
        {
            return await sharing.GetUserWithRoleByUsernameAsync(
                username,
                cancellationToken);
        }

        return null;
    }

    private static UserAccessTarget EnsureCollaboratorTarget(
        UserAccessTarget? target,
        Guid ownerId)
    {
        if (target is null
            || target.Status != UserStatus.Active
            || target.Role != "User"
            || target.UserId == ownerId)
        {
            throw new ValidationFailedException("只能添加有效普通用户为协作者。");
        }

        return target;
    }

    private static UserAccessTarget EnsureTransferTarget(
        UserAccessTarget? target,
        Guid ownerId)
    {
        if (target is null
            || target.Status != UserStatus.Active
            || target.Role != "User"
            || target.UserId == ownerId)
        {
            throw new ValidationFailedException("只能转交给有效普通用户。");
        }

        return target;
    }

    private static CollaboratorPermission ParsePermission(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "view" => CollaboratorPermission.View,
            "edit" => CollaboratorPermission.Edit,
            _ => throw new ValidationFailedException("协作者权限只能是 view 或 edit。")
        };
    }

    private static string ShareLinkStatus(ShareLink link, DateTimeOffset now)
    {
        if (link.RevokedAt is not null)
        {
            return "Revoked";
        }

        return link.ExpiresAt is not null && link.ExpiresAt <= now
            ? "Expired"
            : "Active";
    }

    private static IReadOnlyList<CollaboratorView> ToCollaboratorViews(
        IReadOnlyList<CollaboratorListItem> collaborators)
    {
        return collaborators
            .Select(item => new CollaboratorView(
                item.UserId,
                item.Username,
                item.DisplayName,
                item.Permission.ToString(),
                item.UpdatedAt))
            .ToList();
    }

    private static CollaboratorView ToView(
        UserAccessTarget user,
        DiagramCollaborator collaborator)
    {
        return new CollaboratorView(
            user.UserId,
            user.Username,
            user.DisplayName,
            collaborator.Permission.ToString(),
            collaborator.UpdatedAt);
    }
}
