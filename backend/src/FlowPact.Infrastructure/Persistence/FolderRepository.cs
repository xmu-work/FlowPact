using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FlowPact.Infrastructure.Persistence;

public sealed class FolderRepository(FlowPactDbContext dbContext) : IFolderRepository
{
    public Task AddAsync(Folder folder, CancellationToken cancellationToken)
    {
        dbContext.Folders.Add(folder);
        return Task.CompletedTask;
    }

    public Task<Folder?> GetTrackedAsync(
        Guid folderId,
        CancellationToken cancellationToken)
    {
        return dbContext.Folders.SingleOrDefaultAsync(
            folder => folder.Id == folderId,
            cancellationToken);
    }

    public Task<bool> NameExistsAsync(
        Guid ownerId,
        string name,
        Guid? excludedFolderId,
        CancellationToken cancellationToken)
    {
        var normalizedName = name.Trim().ToLowerInvariant();
        return dbContext.Folders
            .AsNoTracking()
            .AnyAsync(
                folder => folder.OwnerId == ownerId
                    && folder.Name.ToLower() == normalizedName
                    && folder.Id != excludedFolderId,
                cancellationToken);
    }

    public Task<bool> BelongsToAsync(
        Guid folderId,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        return dbContext.Folders
            .AsNoTracking()
            .AnyAsync(
                folder => folder.Id == folderId && folder.OwnerId == ownerId,
                cancellationToken);
    }

    public Task MoveDiagramsToRootAsync(
        Guid folderId,
        Guid ownerId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return dbContext.Diagrams
            .Where(diagram => diagram.FolderId == folderId && diagram.OwnerId == ownerId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(diagram => diagram.FolderId, (Guid?)null)
                    .SetProperty(diagram => diagram.UpdatedAt, now),
                cancellationToken);
    }

    public void Remove(Folder folder)
    {
        dbContext.Folders.Remove(folder);
    }

    public async Task<IReadOnlyList<FolderListItem>> ListByOwnerAsync(
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        var items = await (
                from folder in dbContext.Folders.AsNoTracking()
                where folder.OwnerId == ownerId
                orderby folder.Name
                select new
                {
                    folder.Id,
                    folder.Name,
                    DiagramCount = dbContext.Diagrams.Count(
                        diagram => diagram.FolderId == folder.Id
                            && diagram.OwnerId == ownerId
                            && diagram.Status == Domain.Entities.DiagramStatus.Active),
                    folder.CreatedAt,
                    folder.UpdatedAt
                })
            .ToListAsync(cancellationToken);

        return items
            .Select(item => new FolderListItem(
                item.Id,
                item.Name,
                item.DiagramCount,
                item.CreatedAt,
                item.UpdatedAt))
            .ToList();
    }
}
