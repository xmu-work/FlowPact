namespace FlowPact.Application.Sharing;

public sealed record ShareLinkCreatedView(
    Guid Id,
    string Token,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt);

public sealed record ShareLinkStatusView(
    Guid Id,
    string Status,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt,
    long AccessCount,
    DateTimeOffset CreatedAt);

public sealed record CollaboratorView(
    Guid UserId,
    string Username,
    string DisplayName,
    string Permission,
    DateTimeOffset UpdatedAt);

public sealed record DiagramSharingView(
    IReadOnlyList<ShareLinkStatusView> Links,
    IReadOnlyList<CollaboratorView> Collaborators);

public sealed record SharedDiagramView(
    string Title,
    string OwnerName,
    string Content,
    int CurrentVersionNo,
    DateTimeOffset UpdatedAt);
