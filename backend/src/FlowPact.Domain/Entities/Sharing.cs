namespace FlowPact.Domain.Entities;

public enum CollaboratorPermission
{
    View,
    Edit
}

public sealed class DiagramCollaborator
{
    private DiagramCollaborator()
    {
    }

    public DiagramCollaborator(
        Guid diagramId,
        Guid userId,
        CollaboratorPermission permission,
        DateTimeOffset now)
    {
        DiagramId = diagramId;
        UserId = userId;
        Permission = permission;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid DiagramId { get; private set; }

    public Guid UserId { get; private set; }

    public CollaboratorPermission Permission { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public void ChangePermission(CollaboratorPermission permission, DateTimeOffset now)
    {
        Permission = permission;
        UpdatedAt = now;
    }
}

public sealed class ShareLink
{
    private ShareLink()
    {
    }

    public ShareLink(
        Guid id,
        Guid diagramId,
        string tokenHash,
        DateTimeOffset? expiresAt,
        Guid createdBy,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        Id = id;
        DiagramId = diagramId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        CreatedBy = createdBy;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid DiagramId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public long AccessCount { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsActive(DateTimeOffset now)
    {
        return RevokedAt is null && (ExpiresAt is null || ExpiresAt > now);
    }

    public void Revoke(DateTimeOffset now)
    {
        RevokedAt ??= now;
    }

    public void RegisterAccess()
    {
        AccessCount += 1;
    }
}
