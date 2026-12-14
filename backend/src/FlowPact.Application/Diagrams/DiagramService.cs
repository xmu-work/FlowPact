using System.Text;
using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Diagrams;

public sealed class DiagramService(
    IDiagramRepository diagrams,
    IFolderRepository folders,
    IUnitOfWork unitOfWork,
    IClock clock,
    DiagramLimits limits)
{
    public const string DefaultXml = "<mxfile host=\"FlowPact\"></mxfile>";
    private const int VersionRetentionLimit = 20;

    public async Task<DiagramListPage> ListAsync(
        AuthenticatedSession user,
        ListDiagramsQuery query,
        CancellationToken cancellationToken)
    {
        ValidateListQuery(query);
        var folderId = ParseFolderFilter(query.FolderId, out var rootOnly);
        var filter = new DiagramListFilter(
            query.Scope,
            query.Search?.Trim(),
            folderId,
            rootOnly,
            query.CreatedFrom,
            query.CreatedTo,
            query.Sort,
            query.Page,
            query.PageSize);
        var result = await diagrams.ListAsync(user.UserId, filter, cancellationToken);
        return new DiagramListPage(result.Items, result.Page, result.PageSize, result.Total);
    }

    public async Task<WorkspaceSummaryView> GetSummaryAsync(
        AuthenticatedSession user,
        CancellationToken cancellationToken)
    {
        var localNow = clock.UtcNow.ToOffset(TimeSpan.FromHours(8));
        var todayStart = new DateTimeOffset(localNow.Date, TimeSpan.FromHours(8));
        var counts = await diagrams.GetSummaryAsync(
            user.UserId,
            todayStart,
            todayStart.AddDays(1),
            cancellationToken);
        return new WorkspaceSummaryView(
            counts.OwnedCount,
            counts.SharedCount,
            counts.UpdatedTodayCount,
            counts.LastUpdatedAt);
    }

    public async Task<IReadOnlyList<FolderView>> ListFoldersAsync(
        AuthenticatedSession user,
        CancellationToken cancellationToken)
    {
        var items = await folders.ListByOwnerAsync(user.UserId, cancellationToken);
        return items
            .Select(item => new FolderView(
                item.Id,
                item.Name,
                item.DiagramCount,
                item.CreatedAt,
                item.UpdatedAt))
            .ToList();
    }

    public async Task<DiagramDetailView> CreateAsync(
        AuthenticatedSession user,
        CreateDiagramCommand command,
        CancellationToken cancellationToken)
    {
        var title = command.Title.Trim();
        if (title.Length is < 1 or > 200)
        {
            throw new ValidationFailedException(
                "图标题不能为空且不能超过 200 个字符。",
                new Dictionary<string, string[]> { ["title"] = ["请输入 1 到 200 个字符的标题。"] });
        }

        if (command.FolderId is not null
            && !await folders.BelongsToAsync(
                command.FolderId.Value,
                user.UserId,
                cancellationToken))
        {
            throw new ValidationFailedException("所选文件夹不存在。");
        }

        var now = clock.UtcNow;
        var diagram = new Diagram(
            Guid.CreateVersion7(),
            user.UserId,
            command.FolderId,
            title,
            now);
        var sizeBytes = Encoding.UTF8.GetByteCount(DefaultXml);
        diagram.SetInitialContentSize(sizeBytes, now);
        var content = new DiagramContent(diagram.Id, DefaultXml, sizeBytes, now);
        var initialVersion = new DiagramVersion(
            Guid.CreateVersion7(),
            diagram.Id,
            1,
            DefaultXml,
            sizeBytes,
            user.UserId,
            now);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await diagrams.AddAsync(diagram, content, initialVersion, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToDetail(diagram, user.DisplayName, user.Role, user.UserId);
    }

    public async Task<DiagramDetailView> GetAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var diagram = await GetOwnedActiveDiagramAsync(user.UserId, diagramId, cancellationToken);
        return ToDetail(diagram, user.DisplayName, user.Role, user.UserId);
    }

    public async Task<DiagramContentView> GetContentAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var diagram = await GetOwnedActiveDiagramAsync(user.UserId, diagramId, cancellationToken);
        var content = await diagrams.GetContentAsync(diagram.Id, cancellationToken)
            ?? throw new ResourceNotFoundException("图内容");
        return new DiagramContentView(
            diagram.Id,
            content.Xml,
            diagram.CurrentVersionNo,
            content.UpdatedAt);
    }

    public async Task<DiagramContentView> SaveContentAsync(
        AuthenticatedSession user,
        SaveDiagramContentCommand command,
        CancellationToken cancellationToken)
    {
        if (command.BaseVersionNo < 1)
        {
            throw new ValidationFailedException("基础版本号必须大于等于 1。");
        }

        var contentSizeBytes = Encoding.UTF8.GetByteCount(command.Content);
        if (contentSizeBytes > limits.MaxContentBytes)
        {
            throw new ContentTooLargeException(limits.MaxContentBytes);
        }

        var diagram = await GetOwnedActiveDiagramAsync(
            user.UserId,
            command.DiagramId,
            cancellationToken);

        if (diagram.CurrentVersionNo != command.BaseVersionNo)
        {
            throw new DiagramVersionConflictException(diagram.CurrentVersionNo);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var now = clock.UtcNow;
        var newVersionNo = command.BaseVersionNo + 1;
        var advanced = await diagrams.TryAdvanceVersionAsync(
            diagram.Id,
            user.UserId,
            command.BaseVersionNo,
            newVersionNo,
            contentSizeBytes,
            now,
            cancellationToken);
        if (!advanced)
        {
            var current = await diagrams.GetActiveMetadataAsync(diagram.Id, cancellationToken);
            if (current is null || current.OwnerId != user.UserId)
            {
                throw new ResourceNotFoundException("图");
            }

            throw new DiagramVersionConflictException(current.CurrentVersionNo);
        }

        if (!await diagrams.ReplaceContentAsync(
                diagram.Id,
                command.Content,
                contentSizeBytes,
                now,
                cancellationToken))
        {
            throw new ResourceNotFoundException("图内容");
        }

        await diagrams.AddVersionAsync(
            new DiagramVersion(
                Guid.CreateVersion7(),
                diagram.Id,
                newVersionNo,
                command.Content,
                contentSizeBytes,
                user.UserId,
                now),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await diagrams.PruneVersionsAsync(
            diagram.Id,
            VersionRetentionLimit,
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new DiagramContentView(
            diagram.Id,
            command.Content,
            newVersionNo,
            now);
    }

    private async Task<Diagram> GetOwnedActiveDiagramAsync(
        Guid userId,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var diagram = await diagrams.GetActiveMetadataAsync(diagramId, cancellationToken);
        if (diagram is null || diagram.OwnerId != userId)
        {
            throw new ResourceNotFoundException("图");
        }

        return diagram;
    }

    private static DiagramDetailView ToDetail(
        Diagram diagram,
        string ownerName,
        string role,
        Guid currentUserId)
    {
        var isOwner = diagram.OwnerId == currentUserId;
        return new DiagramDetailView(
            diagram.Id,
            diagram.Title,
            diagram.OwnerId,
            ownerName,
            diagram.FolderId,
            null,
            isOwner ? "Owner" : "View",
            diagram.Status.ToString(),
            diagram.ContentSizeBytes,
            diagram.CurrentVersionNo,
            diagram.CreatedAt,
            diagram.UpdatedAt,
            diagram.DeletedAt,
            diagram.PurgeAt,
            !isOwner,
            isOwner && role != "Guest",
            isOwner && role != "Guest",
            isOwner && role != "Guest",
            true,
            isOwner && role == "User");
    }

    private static void ValidateListQuery(ListDiagramsQuery query)
    {
        if (query.Scope is not ("owned" or "shared" or "all"))
        {
            throw new ValidationFailedException("scope 参数无效。");
        }

        if (query.Sort is not ("updated_desc" or "created_desc" or "title_asc"))
        {
            throw new ValidationFailedException("sort 参数无效。");
        }

        if (query.Page < 1 || query.PageSize is < 1 or > 100)
        {
            throw new ValidationFailedException("分页参数无效。");
        }

        if (query.CreatedFrom is not null
            && query.CreatedTo is not null
            && query.CreatedFrom > query.CreatedTo)
        {
            throw new ValidationFailedException("创建时间范围无效。");
        }
    }

    private static Guid? ParseFolderFilter(string? folderId, out bool rootOnly)
    {
        rootOnly = string.Equals(folderId, "root", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(folderId) || rootOnly)
        {
            return null;
        }

        if (!Guid.TryParse(folderId, out var parsed))
        {
            throw new ValidationFailedException("folderId 参数无效。");
        }

        return parsed;
    }
}
