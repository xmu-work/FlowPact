namespace FlowPact.Application.Administration;

public sealed record ManagedUserView(
    Guid Id,
    string Username,
    string DisplayName,
    string Role,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ManagedUserPageView(
    IReadOnlyList<ManagedUserView> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record RoleView(
    string Code,
    string Name,
    IReadOnlyList<string> Permissions);

public sealed record AuditLogView(
    Guid Id,
    Guid? ActorUserId,
    string? ActorUsername,
    string? ActorDisplayName,
    string Action,
    string ObjectType,
    string? ObjectId,
    string? Detail,
    DateTimeOffset CreatedAt);

public sealed record AuditLogPageView(
    IReadOnlyList<AuditLogView> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record AdminDiagramView(
    Guid Id,
    string Title,
    Guid OwnerId,
    string OwnerName,
    int SizeBytes,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record AdminDiagramPageView(
    IReadOnlyList<AdminDiagramView> Items,
    int Page,
    int PageSize,
    int Total);

public sealed record AuditLogQuery(
    string? Actor,
    string? ObjectType,
    string? ObjectId,
    string? Action,
    string? Search,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize);
