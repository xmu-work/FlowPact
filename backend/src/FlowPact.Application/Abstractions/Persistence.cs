using FlowPact.Domain.Entities;

namespace FlowPact.Application.Abstractions;

public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);

    Task RollbackAsync(CancellationToken cancellationToken);
}

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken);

    Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken);
}

public interface ISessionRepository
{
    Task AddAsync(UserSession session, CancellationToken cancellationToken);

    Task<UserSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<AuthenticatedPrincipal?> GetActivePrincipalAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<int> RevokeOtherSessionsAsync(
        Guid userId,
        Guid currentSessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<int> RevokeAllSessionsAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}

public sealed record AuthenticatedPrincipal(
    Guid SessionId,
    Guid UserId,
    string Username,
    string DisplayName,
    string Role,
    IReadOnlyList<string> Permissions);

public interface IFolderRepository
{
    Task AddAsync(Folder folder, CancellationToken cancellationToken);

    Task<Folder?> GetTrackedAsync(Guid folderId, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(
        Guid ownerId,
        string name,
        Guid? excludedFolderId,
        CancellationToken cancellationToken);

    Task<bool> BelongsToAsync(
        Guid folderId,
        Guid ownerId,
        CancellationToken cancellationToken);

    Task MoveDiagramsToRootAsync(
        Guid folderId,
        Guid ownerId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    void Remove(Folder folder);

    Task<IReadOnlyList<FolderListItem>> ListByOwnerAsync(
        Guid ownerId,
        CancellationToken cancellationToken);
}

public sealed record FolderListItem(
    Guid Id,
    string Name,
    int DiagramCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public interface IDiagramRepository
{
    Task AddAsync(
        Diagram diagram,
        DiagramContent content,
        DiagramVersion initialVersion,
        CancellationToken cancellationToken);

    Task<PagedDiagramResult> ListAsync(
        Guid ownerId,
        DiagramListFilter filter,
        CancellationToken cancellationToken);

    Task<DiagramSummaryCounts> GetSummaryAsync(
        Guid ownerId,
        DateTimeOffset todayStart,
        DateTimeOffset tomorrowStart,
        CancellationToken cancellationToken);

    Task<Diagram?> GetActiveMetadataAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    Task<DiagramAccessInfo?> GetActiveAccessAsync(
        Guid diagramId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<Diagram?> GetTrackedAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    Task<Diagram?> LockActiveForUpdateAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    Task<DiagramContent?> GetContentAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    Task<bool> TryAdvanceVersionAsync(
        Guid diagramId,
        Guid actorUserId,
        int expectedVersionNo,
        int newVersionNo,
        int contentSizeBytes,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<bool> ReplaceContentAsync(
        Guid diagramId,
        string xml,
        int sizeBytes,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task AddVersionAsync(
        DiagramVersion version,
        CancellationToken cancellationToken);

    Task PruneVersionsAsync(
        Guid diagramId,
        int versionsToKeep,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DiagramListItem>> ListRecycleBinAsync(
        Guid ownerId,
        CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ListOwnedTitlesAsync(
        Guid ownerId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DiagramVersionListItem>> ListVersionsAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    Task<DiagramVersion?> GetVersionAsync(
        Guid diagramId,
        int versionNo,
        CancellationToken cancellationToken);

    void Remove(Diagram diagram);

    Task<int> PurgeExpiredAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken);
}

public interface ISharingRepository
{
    Task AddShareLinkAsync(
        ShareLink link,
        CancellationToken cancellationToken);

    Task<ShareLink?> GetShareLinkByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken);

    Task<ShareLink?> GetTrackedShareLinkAsync(
        Guid linkId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ShareLink>> ListShareLinksAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    Task<bool> RegisterShareAccessAsync(
        Guid linkId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task AddCollaboratorAsync(
        DiagramCollaborator collaborator,
        CancellationToken cancellationToken);

    Task<DiagramCollaborator?> GetTrackedCollaboratorAsync(
        Guid diagramId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CollaboratorListItem>> ListCollaboratorsAsync(
        Guid diagramId,
        CancellationToken cancellationToken);

    void RemoveCollaborator(DiagramCollaborator collaborator);

    Task<UserAccessTarget?> GetUserWithRoleAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<UserAccessTarget?> GetUserWithRoleByUsernameAsync(
        string username,
        CancellationToken cancellationToken);
}

public sealed record DiagramAccessInfo(
    Diagram Diagram,
    string OwnerName,
    string? FolderName,
    string Access);

public sealed record CollaboratorListItem(
    Guid UserId,
    string Username,
    string DisplayName,
    CollaboratorPermission Permission,
    DateTimeOffset UpdatedAt);

public sealed record UserAccessTarget(
    Guid UserId,
    string Username,
    string DisplayName,
    UserStatus Status,
    string Role);

public interface IAdminRepository
{
    Task<AdminUserPage> ListUsersAsync(
        string? search,
        string? role,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<AdminUserRecord?> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<User?> GetTrackedUserEntityAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<bool> UsernameExistsAsync(
        string username,
        CancellationToken cancellationToken);

    Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken);

    Task AddUserAsync(
        User user,
        UserRole userRole,
        CancellationToken cancellationToken);

    Task<UserRole?> GetTrackedUserRoleAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminRoleRecord>> ListRolesAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RolePermission>> ListTrackedRolePermissionsAsync(
        string roleCode,
        CancellationToken cancellationToken);

    void RemoveRolePermissions(IEnumerable<RolePermission> permissions);

    void AddRolePermissions(IEnumerable<RolePermission> permissions);

    Task<AuditLogPage> ListAuditLogsAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken);

    Task<AdminDiagramPage> ListDiagramsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}

public sealed record AdminUserPage(
    IReadOnlyList<AdminUserRecord> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record AdminUserRecord(
    Guid Id,
    string Username,
    string DisplayName,
    string Role,
    UserStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record AdminRoleRecord(
    string Code,
    string Name,
    IReadOnlyList<string> Permissions);

public sealed record AuditLogFilter(
    string? Actor,
    string? ObjectType,
    string? ObjectId,
    string? Action,
    string? Search,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize);

public sealed record AuditLogPage(
    IReadOnlyList<AuditLogRecord> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record AuditLogRecord(
    Guid Id,
    Guid? ActorUserId,
    string? ActorUsername,
    string? ActorDisplayName,
    string Action,
    string ObjectType,
    string? ObjectId,
    string? Detail,
    DateTimeOffset CreatedAt);

public sealed record AdminDiagramPage(
    IReadOnlyList<AdminDiagramRecord> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record AdminDiagramRecord(
    Guid Id,
    string Title,
    Guid OwnerId,
    string OwnerName,
    int SizeBytes,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record DiagramListFilter(
    string Scope,
    string? Search,
    Guid? FolderId,
    bool RootOnly,
    DateOnly? CreatedFrom,
    DateOnly? CreatedTo,
    string Sort,
    int Page,
    int PageSize);

public sealed record DiagramListItem(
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
    DateTimeOffset? PurgeAt);

public sealed record PagedDiagramResult(
    IReadOnlyList<DiagramListItem> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record DiagramSummaryCounts(
    int OwnedCount,
    int SharedCount,
    int UpdatedTodayCount,
    DateTimeOffset? LastUpdatedAt);

public sealed record DiagramVersionListItem(
    int VersionNo,
    int SizeBytes,
    Guid CreatedBy,
    string CreatedByName,
    DateTimeOffset CreatedAt,
    int? SourceVersionNo);
