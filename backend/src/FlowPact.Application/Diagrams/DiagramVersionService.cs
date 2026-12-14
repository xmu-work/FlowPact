using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Diagrams;

public sealed class DiagramVersionService(
    IDiagramRepository diagrams,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLogs)
{
    private const int VersionRetentionLimit = 20;

    public async Task<IReadOnlyList<DiagramVersionView>> ListAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var access = await DiagramAccessGuard.RequireReadAsync(
            diagrams,
            user,
            diagramId,
            cancellationToken);
        var diagram = access.Diagram;
        var versions = await diagrams.ListVersionsAsync(diagram.Id, cancellationToken);
        return versions
            .Select(version => new DiagramVersionView(
                version.VersionNo,
                version.SizeBytes,
                version.CreatedBy,
                version.CreatedByName,
                version.CreatedAt,
                version.SourceVersionNo,
                version.VersionNo == diagram.CurrentVersionNo))
            .ToList();
    }

    public async Task<DiagramVersionPreviewView> PreviewAsync(
        AuthenticatedSession user,
        Guid diagramId,
        int versionNo,
        CancellationToken cancellationToken)
    {
        var access = await DiagramAccessGuard.RequireReadAsync(
            diagrams,
            user,
            diagramId,
            cancellationToken);
        var diagram = access.Diagram;
        var version = await diagrams.GetVersionAsync(diagram.Id, versionNo, cancellationToken)
            ?? throw new ResourceNotFoundException("历史版本");
        return new DiagramVersionPreviewView(
            diagram.Id,
            version.VersionNo,
            version.Xml,
            version.SizeBytes,
            version.CreatedAt);
    }

    public async Task<DiagramContentView> RestoreAsync(
        AuthenticatedSession user,
        Guid diagramId,
        int versionNo,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var diagram = await diagrams.LockActiveForUpdateAsync(diagramId, cancellationToken);
        if (diagram is null)
        {
            throw new ResourceNotFoundException("图");
        }
        await DiagramAccessGuard.RequireEditAsync(
            diagrams,
            user,
            diagramId,
            cancellationToken);

        var target = await diagrams.GetVersionAsync(diagram.Id, versionNo, cancellationToken)
            ?? throw new ResourceNotFoundException("历史版本");
        var now = clock.UtcNow;
        var newVersionNo = diagram.CurrentVersionNo + 1;
        diagram.AdvanceVersion(newVersionNo, target.SizeBytes, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!await diagrams.ReplaceContentAsync(
                diagram.Id,
                target.Xml,
                target.SizeBytes,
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
                target.Xml,
                target.SizeBytes,
                user.UserId,
                now,
                sourceVersionNo: target.VersionNo),
            cancellationToken);
        auditLogs.Add(
            user.UserId,
            "diagram.version.restore",
            "Diagram",
            diagram.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["sourceVersionNo"] = target.VersionNo,
                ["newVersionNo"] = newVersionNo
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await diagrams.PruneVersionsAsync(
            diagram.Id,
            VersionRetentionLimit,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new DiagramContentView(
            diagram.Id,
            target.Xml,
            newVersionNo,
            now);
    }

}

public sealed class DiagramMaintenanceService(
    IDiagramRepository diagrams,
    IClock clock)
{
    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        return diagrams.PurgeExpiredAsync(clock.UtcNow, cancellationToken);
    }
}
