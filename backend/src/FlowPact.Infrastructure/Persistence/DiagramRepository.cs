using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FlowPact.Infrastructure.Persistence;

public sealed class DiagramRepository(FlowPactDbContext dbContext) : IDiagramRepository
{
    public Task AddAsync(
        Diagram diagram,
        DiagramContent content,
        DiagramVersion initialVersion,
        CancellationToken cancellationToken)
    {
        dbContext.Diagrams.Add(diagram);
        dbContext.DiagramContents.Add(content);
        dbContext.DiagramVersions.Add(initialVersion);
        return Task.CompletedTask;
    }

    public async Task<PagedDiagramResult> ListAsync(
        Guid ownerId,
        DiagramListFilter filter,
        CancellationToken cancellationToken)
    {
        if (filter.Scope == "shared")
        {
            return new PagedDiagramResult([], filter.Page, filter.PageSize, 0);
        }

        var query =
            from diagram in dbContext.Diagrams.AsNoTracking()
            join owner in dbContext.Users.AsNoTracking() on diagram.OwnerId equals owner.Id
            join folder in dbContext.Folders.AsNoTracking()
                on diagram.FolderId equals (Guid?)folder.Id into folderJoin
            from folder in folderJoin.DefaultIfEmpty()
            where diagram.OwnerId == ownerId && diagram.Status == DiagramStatus.Active
            select new
            {
                diagram,
                OwnerName = owner.DisplayName,
                FolderName = folder == null ? null : folder.Name
            };

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            query = query.Where(item => item.diagram.Title.Contains(filter.Search));
        }

        if (filter.RootOnly)
        {
            query = query.Where(item => item.diagram.FolderId == null);
        }
        else if (filter.FolderId is not null)
        {
            query = query.Where(item => item.diagram.FolderId == filter.FolderId);
        }

        if (filter.CreatedFrom is not null)
        {
            var from = new DateTimeOffset(
                filter.CreatedFrom.Value.ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero);
            query = query.Where(item => item.diagram.CreatedAt >= from);
        }

        if (filter.CreatedTo is not null)
        {
            var to = new DateTimeOffset(
                filter.CreatedTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero);
            query = query.Where(item => item.diagram.CreatedAt < to);
        }

        query = filter.Sort switch
        {
            "created_desc" => query.OrderByDescending(item => item.diagram.CreatedAt),
            "title_asc" => query.OrderBy(item => item.diagram.Title),
            _ => query.OrderByDescending(item => item.diagram.UpdatedAt)
        };

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new DiagramListItem(
                row.diagram.Id,
                row.diagram.Title,
                row.diagram.OwnerId,
                row.OwnerName,
                row.diagram.FolderId,
                row.FolderName,
                "Owner",
                row.diagram.Status == DiagramStatus.Active ? "Active" : "RecycleBin",
                row.diagram.ContentSizeBytes,
                row.diagram.CurrentVersionNo,
                row.diagram.CreatedAt,
                row.diagram.UpdatedAt,
                row.diagram.DeletedAt,
                row.diagram.PurgeAt))
            .ToList();
        return new PagedDiagramResult(items, filter.Page, filter.PageSize, total);
    }

    public async Task<DiagramSummaryCounts> GetSummaryAsync(
        Guid ownerId,
        DateTimeOffset todayStart,
        DateTimeOffset tomorrowStart,
        CancellationToken cancellationToken)
    {
        var owned = dbContext.Diagrams
            .AsNoTracking()
            .Where(diagram => diagram.OwnerId == ownerId
                && diagram.Status == DiagramStatus.Active);
        var ownedCount = await owned.CountAsync(cancellationToken);
        var updatedTodayCount = await owned
            .CountAsync(
                diagram => diagram.UpdatedAt >= todayStart
                    && diagram.UpdatedAt < tomorrowStart,
                cancellationToken);
        var lastUpdatedAt = await owned
            .OrderByDescending(diagram => diagram.UpdatedAt)
            .Select(diagram => (DateTimeOffset?)diagram.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new DiagramSummaryCounts(ownedCount, 0, updatedTodayCount, lastUpdatedAt);
    }

    public Task<Diagram?> GetActiveMetadataAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return dbContext.Diagrams
            .AsNoTracking()
            .SingleOrDefaultAsync(
                diagram => diagram.Id == diagramId && diagram.Status == DiagramStatus.Active,
                cancellationToken);
    }

    public Task<Diagram?> GetTrackedAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return dbContext.Diagrams.SingleOrDefaultAsync(
            diagram => diagram.Id == diagramId,
            cancellationToken);
    }

    public Task<Diagram?> LockActiveForUpdateAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return dbContext.Diagrams
            .FromSqlInterpolated(
                $"SELECT * FROM diagrams WHERE id = {diagramId} AND status = {"Active"} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<DiagramContent?> GetContentAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return dbContext.DiagramContents
            .AsNoTracking()
            .SingleOrDefaultAsync(content => content.DiagramId == diagramId, cancellationToken);
    }

    public async Task<bool> TryAdvanceVersionAsync(
        Guid diagramId,
        Guid ownerId,
        int expectedVersionNo,
        int newVersionNo,
        int contentSizeBytes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await dbContext.Diagrams
            .Where(diagram => diagram.Id == diagramId
                && diagram.OwnerId == ownerId
                && diagram.Status == DiagramStatus.Active
                && diagram.CurrentVersionNo == expectedVersionNo)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(diagram => diagram.CurrentVersionNo, newVersionNo)
                    .SetProperty(diagram => diagram.ContentSizeBytes, contentSizeBytes)
                    .SetProperty(diagram => diagram.UpdatedAt, now),
                cancellationToken);
        return affected == 1;
    }

    public async Task<bool> ReplaceContentAsync(
        Guid diagramId,
        string xml,
        int sizeBytes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await dbContext.DiagramContents
            .Where(content => content.DiagramId == diagramId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(content => content.Xml, xml)
                    .SetProperty(content => content.SizeBytes, sizeBytes)
                    .SetProperty(content => content.UpdatedAt, now),
                cancellationToken);
        return affected == 1;
    }

    public Task AddVersionAsync(
        DiagramVersion version,
        CancellationToken cancellationToken)
    {
        dbContext.DiagramVersions.Add(version);
        return Task.CompletedTask;
    }

    public async Task PruneVersionsAsync(
        Guid diagramId,
        int versionsToKeep,
        CancellationToken cancellationToken)
    {
        var staleIds = await dbContext.DiagramVersions
            .AsNoTracking()
            .Where(version => version.DiagramId == diagramId)
            .OrderByDescending(version => version.VersionNo)
            .Skip(versionsToKeep)
            .Select(version => version.Id)
            .ToListAsync(cancellationToken);
        if (staleIds.Count == 0)
        {
            return;
        }

        await dbContext.DiagramVersions
            .Where(version => staleIds.Contains(version.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DiagramListItem>> ListRecycleBinAsync(
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        var rows = await (
                from diagram in dbContext.Diagrams.AsNoTracking()
                join owner in dbContext.Users.AsNoTracking() on diagram.OwnerId equals owner.Id
                join folder in dbContext.Folders.AsNoTracking()
                    on diagram.FolderId equals (Guid?)folder.Id into folderJoin
                from folder in folderJoin.DefaultIfEmpty()
                where diagram.OwnerId == ownerId && diagram.Status == DiagramStatus.RecycleBin
                orderby diagram.DeletedAt descending
                select new
                {
                    diagram,
                    OwnerName = owner.DisplayName,
                    FolderName = folder == null ? null : folder.Name
                })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row => new DiagramListItem(
                row.diagram.Id,
                row.diagram.Title,
                row.diagram.OwnerId,
                row.OwnerName,
                row.diagram.FolderId,
                row.FolderName,
                "Owner",
                "RecycleBin",
                row.diagram.ContentSizeBytes,
                row.diagram.CurrentVersionNo,
                row.diagram.CreatedAt,
                row.diagram.UpdatedAt,
                row.diagram.DeletedAt,
                row.diagram.PurgeAt))
            .ToList();
    }

    public async Task<IReadOnlySet<string>> ListOwnedTitlesAsync(
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        var titles = await dbContext.Diagrams
            .AsNoTracking()
            .Where(diagram => diagram.OwnerId == ownerId)
            .Select(diagram => diagram.Title)
            .ToListAsync(cancellationToken);
        return titles.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<DiagramVersionListItem>> ListVersionsAsync(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return await (
                from version in dbContext.DiagramVersions.AsNoTracking()
                join user in dbContext.Users.AsNoTracking() on version.CreatedBy equals user.Id
                where version.DiagramId == diagramId
                orderby version.VersionNo descending
                select new DiagramVersionListItem(
                    version.VersionNo,
                    version.SizeBytes,
                    version.CreatedBy,
                    user.DisplayName,
                    version.CreatedAt,
                    version.SourceVersionNo))
            .ToListAsync(cancellationToken);
    }

    public Task<DiagramVersion?> GetVersionAsync(
        Guid diagramId,
        int versionNo,
        CancellationToken cancellationToken)
    {
        return dbContext.DiagramVersions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                version => version.DiagramId == diagramId && version.VersionNo == versionNo,
                cancellationToken);
    }

    public void Remove(Diagram diagram)
    {
        dbContext.Diagrams.Remove(diagram);
    }

    public Task<int> PurgeExpiredAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return dbContext.Diagrams
            .Where(diagram => diagram.Status == DiagramStatus.RecycleBin
                && diagram.PurgeAt != null
                && diagram.PurgeAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
