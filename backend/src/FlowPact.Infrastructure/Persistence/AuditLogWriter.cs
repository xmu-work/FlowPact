using System.Text.Json;
using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;

namespace FlowPact.Infrastructure.Persistence;

public sealed class AuditLogWriter(
    FlowPactDbContext dbContext,
    IClock clock) : IAuditLogWriter
{
    private static readonly string[] ForbiddenDetailFragments =
    [
        "password",
        "token",
        "xml",
        "content"
    ];

    public void Add(
        Guid? actorUserId,
        string action,
        string objectType,
        string? objectId,
        IReadOnlyDictionary<string, object?>? detail = null)
    {
        var safeDetail = detail?
            .Where(item => !ForbiddenDetailFragments.Any(fragment =>
                item.Key.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(item => item.Key, item => item.Value);
        dbContext.AuditLogs.Add(
            new AuditLog(
                Guid.CreateVersion7(),
                actorUserId,
                action,
                objectType,
                objectId,
                safeDetail is null ? null : JsonSerializer.Serialize(safeDetail),
                clock.UtcNow));
    }
}
