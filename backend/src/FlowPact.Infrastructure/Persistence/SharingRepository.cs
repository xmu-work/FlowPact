using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FlowPact.Infrastructure.Persistence;

public sealed class SharingRepository(FlowPactDbContext dbContext) : ISharingRepository
{
    public Task AddShareLinkAsync(
        ShareLink link,
        CancellationToken cancellationToken)
    {
        dbContext.ShareLinks.Add(link);
        return Task.CompletedTask;
    }

    public Task<ShareLink?> GetShareLinkByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        return dbContext.ShareLinks
            .AsNoTracking()
            .SingleOrDefaultAsync(link => link.TokenHash == tokenHash, cancellationToken);
    }

    public Task<ShareLink?> GetTrackedShareLinkAsync(
        Guid linkId,
        CancellationToken cancellationToken)
    {
        return dbContext.ShareLinks.SingleOrDefaultAsync(
            link => link.Id == linkId,
            cancellationToken);
    }

    public Task<IReadOnlyList<ShareLink>> ListShareLinksAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return ListAsync(diagramId, cancellationToken);
    }

    public async Task<bool> RegisterShareAccessAsync(
        Guid linkId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await dbContext.ShareLinks
            .Where(link => link.Id == linkId
                && link.RevokedAt == null
                && (link.ExpiresAt == null || link.ExpiresAt > now)
                && dbContext.Diagrams.Any(diagram =>
                    diagram.Id == link.DiagramId
                    && diagram.Status == DiagramStatus.Active))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    link => link.AccessCount,
                    link => link.AccessCount + 1),
                cancellationToken);
        return affected == 1;
    }

    public Task AddCollaboratorAsync(
        DiagramCollaborator collaborator,
        CancellationToken cancellationToken)
    {
        dbContext.DiagramCollaborators.Add(collaborator);
        return Task.CompletedTask;
    }

    public Task<DiagramCollaborator?> GetTrackedCollaboratorAsync(
        Guid diagramId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return dbContext.DiagramCollaborators.SingleOrDefaultAsync(
            item => item.DiagramId == diagramId && item.UserId == userId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<CollaboratorListItem>> ListCollaboratorsAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return await (
                from collaborator in dbContext.DiagramCollaborators.AsNoTracking()
                join user in dbContext.Users.AsNoTracking() on collaborator.UserId equals user.Id
                where collaborator.DiagramId == diagramId
                orderby user.DisplayName
                select new CollaboratorListItem(
                    collaborator.UserId,
                    user.Username,
                    user.DisplayName,
                    collaborator.Permission,
                    collaborator.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public void RemoveCollaborator(DiagramCollaborator collaborator)
    {
        dbContext.DiagramCollaborators.Remove(collaborator);
    }

    public async Task<UserAccessTarget?> GetUserWithRoleAsync(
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
                    user.Id,
                    user.Username,
                    user.DisplayName,
                    user.Status,
                    userRole.RoleCode
                })
            .SingleOrDefaultAsync(cancellationToken);
        return row is null
            ? null
            : new UserAccessTarget(
                row.Id,
                row.Username,
                row.DisplayName,
                row.Status,
                row.RoleCode);
    }

    public async Task<UserAccessTarget?> GetUserWithRoleByUsernameAsync(
        string username,
        CancellationToken cancellationToken)
    {
        var normalizedUsername = username.Trim().ToLowerInvariant();
        var row = await (
                from user in dbContext.Users.AsNoTracking()
                join userRole in dbContext.UserRoles.AsNoTracking()
                    on user.Id equals userRole.UserId
                where user.Username == normalizedUsername
                select new
                {
                    user.Id,
                    user.Username,
                    user.DisplayName,
                    user.Status,
                    userRole.RoleCode
                })
            .SingleOrDefaultAsync(cancellationToken);
        return row is null
            ? null
            : new UserAccessTarget(
                row.Id,
                row.Username,
                row.DisplayName,
                row.Status,
                row.RoleCode);
    }

    private async Task<IReadOnlyList<ShareLink>> ListAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return await dbContext.ShareLinks
            .AsNoTracking()
            .Where(link => link.DiagramId == diagramId)
            .OrderByDescending(link => link.CreatedAt)
            .ToListAsync(cancellationToken);
    }
}
