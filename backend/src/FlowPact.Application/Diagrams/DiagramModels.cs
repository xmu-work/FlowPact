using FlowPact.Application.Abstractions;

namespace FlowPact.Application.Diagrams;

public sealed record DiagramLimits(int MaxContentBytes);

public sealed record ListDiagramsQuery(
    string Scope,
    string? Search,
    string? FolderId,
    DateOnly? CreatedFrom,
    DateOnly? CreatedTo,
    string Sort,
    int Page,
    int PageSize);

public sealed record WorkspaceSummaryView(
    int OwnedCount,
    int SharedCount,
    int UpdatedTodayCount,
    DateTimeOffset? LastUpdatedAt);

public sealed record FolderView(
    Guid Id,
    string Name,
    int DiagramCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record DiagramDetailView(
    Guid Id,
    string Title,
    Guid OwnerId,
    string OwnerName,
    Guid? FolderId,
    string? FolderName,
    string Access,
    string Status,
    int SizeBytes,
    int CurrentVersionNo,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt,
    DateTimeOffset? PurgeAt,
    bool ReadOnly,
    bool CanDelete,
    bool CanRename,
    bool CanMove,
    bool CanCopy,
    bool CanShare,
    bool CanExport);

public sealed record DiagramContentView(
    Guid DiagramId,
    string Content,
    int CurrentVersionNo,
    DateTimeOffset UpdatedAt);

public sealed record CreateDiagramCommand(string Title, Guid? FolderId);

public sealed record UpdateDiagramCommand(
    bool TitleChanged,
    string? Title,
    bool FolderChanged,
    Guid? FolderId);

public sealed record SaveDiagramContentCommand(
    Guid DiagramId,
    string Content,
    int BaseVersionNo);

public sealed record DiagramListPage(
    IReadOnlyList<DiagramListItem> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record DiagramVersionView(
    int VersionNo,
    int SizeBytes,
    Guid CreatedBy,
    string CreatedByName,
    DateTimeOffset CreatedAt,
    int? SourceVersionNo,
    bool IsCurrent);

public sealed record DiagramVersionPreviewView(
    Guid DiagramId,
    int VersionNo,
    string Content,
    int SizeBytes,
    DateTimeOffset CreatedAt);

public sealed record DiagramExportView(
    string FileName,
    string Content);
