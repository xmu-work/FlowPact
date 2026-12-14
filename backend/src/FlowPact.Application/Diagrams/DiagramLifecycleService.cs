using System.Text;
using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Diagrams;

public sealed class DiagramLifecycleService(
    IDiagramRepository diagrams,
    IFolderRepository folders,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLogs)
{
    private static readonly TimeSpan RecycleBinRetention = TimeSpan.FromDays(30);

    public async Task<DiagramDetailView> UpdateAsync(
        AuthenticatedSession user,
        Guid diagramId,
        UpdateDiagramCommand command,
        CancellationToken cancellationToken)
    {
        if (!command.TitleChanged && !command.FolderChanged)
        {
            throw new ValidationFailedException("至少需要修改标题或文件夹。");
        }

        var title = command.TitleChanged ? ValidateTitle(command.Title) : null;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var diagram = await diagrams.GetTrackedAsync(diagramId, cancellationToken);
        EnsureOwnerAndActive(diagram, user.UserId);

        string? folderName = null;
        if (command.FolderChanged)
        {
            if (command.FolderId is not null)
            {
                var folder = await folders.GetTrackedAsync(
                    command.FolderId.Value,
                    cancellationToken);
                if (folder is null || folder.OwnerId != user.UserId)
                {
                    throw new ValidationFailedException("所选文件夹不存在。");
                }

                folderName = folder.Name;
            }
        }

        var now = clock.UtcNow;
        if (command.TitleChanged)
        {
            diagram!.Rename(title!, now);
        }

        if (command.FolderChanged)
        {
            diagram!.MoveToFolder(command.FolderId, now);
        }

        auditLogs.Add(
            user.UserId,
            "diagram.metadata.update",
            "Diagram",
            diagram!.Id.ToString(),
            new Dictionary<string, object?>
            {
                ["titleChanged"] = command.TitleChanged,
                ["folderChanged"] = command.FolderChanged
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDetail(diagram!, user, folderName);
    }

    public async Task<DiagramDetailView> CopyAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var access = await DiagramAccessGuard.RequireReadAsync(
            diagrams,
            user,
            diagramId,
            cancellationToken);
        var source = access.Diagram;
        var content = await diagrams.GetContentAsync(diagramId, cancellationToken)
            ?? throw new ResourceNotFoundException("图内容");
        var existingTitles = await diagrams.ListOwnedTitlesAsync(
            user.UserId,
            cancellationToken);
        var title = CreateCopyTitle(source.Title, existingTitles);
        var now = clock.UtcNow;
        var copy = new Diagram(
            Guid.CreateVersion7(),
            user.UserId,
            folderId: null,
            title,
            now);
        copy.SetInitialContentSize(content.SizeBytes, now);
        var copyContent = new DiagramContent(copy.Id, content.Xml, content.SizeBytes, now);
        var initialVersion = new DiagramVersion(
            Guid.CreateVersion7(),
            copy.Id,
            1,
            content.Xml,
            content.SizeBytes,
            user.UserId,
            now);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await diagrams.AddAsync(copy, copyContent, initialVersion, cancellationToken);
        auditLogs.Add(
            user.UserId,
            "diagram.copy",
            "Diagram",
            copy.Id.ToString(),
            new Dictionary<string, object?> { ["sourceDiagramId"] = source.Id });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDetail(copy, user, folderName: null);
    }

    public async Task DeleteAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var diagram = await diagrams.GetTrackedAsync(diagramId, cancellationToken);
        EnsureOwnerAndActive(diagram, user.UserId);
        diagram!.MoveToRecycleBin(clock.UtcNow, RecycleBinRetention);
        auditLogs.Add(
            user.UserId,
            "diagram.recycle",
            "Diagram",
            diagram.Id.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<IReadOnlyList<DiagramListItem>> ListRecycleBinAsync(
        AuthenticatedSession user,
        CancellationToken cancellationToken)
    {
        return diagrams.ListRecycleBinAsync(user.UserId, cancellationToken);
    }

    public async Task<DiagramDetailView> RestoreAsync(
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var diagram = await diagrams.GetTrackedAsync(diagramId, cancellationToken);
        if (diagram is null
            || diagram.OwnerId != user.UserId
            || diagram.Status != DiagramStatus.RecycleBin)
        {
            throw new ResourceNotFoundException("回收站中的图");
        }

        var now = clock.UtcNow;
        if (diagram.PurgeAt is not null && diagram.PurgeAt <= now)
        {
            throw new ResourceNotFoundException("回收站中的图");
        }

        diagram.Restore(now);
        auditLogs.Add(
            user.UserId,
            "diagram.restore",
            "Diagram",
            diagram.Id.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDetail(diagram, user, folderName: null);
    }

    public async Task PurgeAsync(
        AuthenticatedSession user,
        Guid diagramId,
        string? confirmation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var diagram = await diagrams.GetTrackedAsync(diagramId, cancellationToken);
        if (diagram is null
            || diagram.OwnerId != user.UserId
            || diagram.Status != DiagramStatus.RecycleBin)
        {
            throw new ResourceNotFoundException("回收站中的图");
        }

        if (!string.Equals(confirmation, diagram.Title, StringComparison.Ordinal))
        {
            throw new ValidationFailedException("请输入完整图标题以确认彻底删除。");
        }

        diagrams.Remove(diagram);
        auditLogs.Add(
            user.UserId,
            "diagram.purge",
            "Diagram",
            diagram.Id.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureOwnerAndActive(Diagram? diagram, Guid userId)
    {
        if (diagram is null
            || diagram.OwnerId != userId
            || diagram.Status != DiagramStatus.Active)
        {
            throw new ResourceNotFoundException("图");
        }
    }

    private static string ValidateTitle(string? value)
    {
        var title = value?.Trim() ?? string.Empty;
        if (title.Length is < 1 or > 200)
        {
            throw new ValidationFailedException(
                "图标题不能为空且不能超过 200 个字符。",
                new Dictionary<string, string[]>
                {
                    ["title"] = ["请输入 1 到 200 个字符的标题。"]
                });
        }

        return title;
    }

    private static string CreateCopyTitle(string sourceTitle, IReadOnlySet<string> existingTitles)
    {
        for (var index = 1; ; index++)
        {
            var suffix = index == 1 ? " - 副本" : $" - 副本 {index}";
            var prefixLength = Math.Max(0, 200 - suffix.Length);
            var prefix = sourceTitle.Length <= prefixLength
                ? sourceTitle
                : sourceTitle[..prefixLength];
            var candidate = $"{prefix}{suffix}";
            if (!existingTitles.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static DiagramDetailView ToDetail(
        Diagram diagram,
        AuthenticatedSession user,
        string? folderName)
    {
        return new DiagramDetailView(
            diagram.Id,
            diagram.Title,
            diagram.OwnerId,
            user.DisplayName,
            diagram.FolderId,
            folderName,
            "Owner",
            diagram.Status.ToString(),
            diagram.ContentSizeBytes,
            diagram.CurrentVersionNo,
            diagram.CreatedAt,
            diagram.UpdatedAt,
            diagram.DeletedAt,
            diagram.PurgeAt,
            false,
            true,
            true,
            true,
            true,
            user.Role == "User",
            true);
    }
}
