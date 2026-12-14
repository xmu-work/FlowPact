namespace FlowPact.Domain.Entities;

public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public AuditLog(
        Guid id,
        Guid? actorUserId,
        string action,
        string objectType,
        string? objectId,
        string? detail,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(objectType);
        Id = id;
        ActorUserId = actorUserId;
        Action = action;
        ObjectType = objectType;
        ObjectId = objectId;
        Detail = detail;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string ObjectType { get; private set; } = string.Empty;

    public string? ObjectId { get; private set; }

    public string? Detail { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
