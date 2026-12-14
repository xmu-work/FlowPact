using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Diagrams;

public sealed class FolderService(
    IFolderRepository folders,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLogWriter auditLogs)
{
    public async Task<IReadOnlyList<FolderView>> ListAsync(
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

    public async Task<FolderView> CreateAsync(
        AuthenticatedSession user,
        string? name,
        CancellationToken cancellationToken)
    {
        var normalizedName = ValidateName(name);
        if (await folders.NameExistsAsync(
                user.UserId,
                normalizedName,
                excludedFolderId: null,
                cancellationToken))
        {
            throw new ValidationFailedException("已存在同名文件夹。");
        }

        var now = clock.UtcNow;
        var folder = new Folder(Guid.CreateVersion7(), user.UserId, normalizedName, now);
        await folders.AddAsync(folder, cancellationToken);
        auditLogs.Add(
            user.UserId,
            "folder.create",
            "Folder",
            folder.Id.ToString(),
            new Dictionary<string, object?> { ["name"] = folder.Name });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(folder, 0);
    }

    public async Task<FolderView> UpdateAsync(
        AuthenticatedSession user,
        Guid folderId,
        string? name,
        CancellationToken cancellationToken)
    {
        var normalizedName = ValidateName(name);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var folder = await folders.GetTrackedAsync(folderId, cancellationToken);
        if (folder is null || folder.OwnerId != user.UserId)
        {
            throw new ResourceNotFoundException("文件夹");
        }

        if (await folders.NameExistsAsync(
                user.UserId,
                normalizedName,
                folderId,
                cancellationToken))
        {
            throw new ValidationFailedException("已存在同名文件夹。");
        }

        folder.Rename(normalizedName, clock.UtcNow);
        auditLogs.Add(
            user.UserId,
            "folder.rename",
            "Folder",
            folder.Id.ToString(),
            new Dictionary<string, object?> { ["name"] = folder.Name });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var items = await folders.ListByOwnerAsync(user.UserId, cancellationToken);
        return ToView(folder, items.Single(item => item.Id == folder.Id).DiagramCount);
    }

    public async Task DeleteAsync(
        AuthenticatedSession user,
        Guid folderId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var folder = await folders.GetTrackedAsync(folderId, cancellationToken);
        if (folder is null || folder.OwnerId != user.UserId)
        {
            throw new ResourceNotFoundException("文件夹");
        }

        await folders.MoveDiagramsToRootAsync(
            folder.Id,
            user.UserId,
            clock.UtcNow,
            cancellationToken);
        folders.Remove(folder);
        auditLogs.Add(
            user.UserId,
            "folder.delete",
            "Folder",
            folder.Id.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static string ValidateName(string? name)
    {
        var normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length is < 1 or > 100)
        {
            throw new ValidationFailedException(
                "文件夹名称不能为空且不能超过 100 个字符。",
                new Dictionary<string, string[]>
                {
                    ["name"] = ["请输入 1 到 100 个字符的文件夹名称。"]
                });
        }

        return normalizedName;
    }

    private static FolderView ToView(Folder folder, int diagramCount)
    {
        return new FolderView(
            folder.Id,
            folder.Name,
            diagramCount,
            folder.CreatedAt,
            folder.UpdatedAt);
    }
}
