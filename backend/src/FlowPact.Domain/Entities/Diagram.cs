namespace FlowPact.Domain.Entities;

public enum DiagramStatus
{
    Active,
    RecycleBin
}

public sealed class Diagram
{
    private Diagram()
    {
    }

    public Diagram(
        Guid id,
        Guid ownerId,
        Guid? folderId,
        string title,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Id = id;
        OwnerId = ownerId;
        FolderId = folderId;
        Title = title.Trim();
        Status = DiagramStatus.Active;
        CurrentVersionNo = 1;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid? FolderId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public DiagramStatus Status { get; private set; }

    public int CurrentVersionNo { get; private set; }

    public int ContentSizeBytes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public DateTimeOffset? PurgeAt { get; private set; }

    public void Rename(string title, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Title = title.Trim();
        UpdatedAt = now;
    }

    public void MoveToFolder(Guid? folderId, DateTimeOffset now)
    {
        FolderId = folderId;
        UpdatedAt = now;
    }

    public void MoveToRecycleBin(DateTimeOffset now, TimeSpan retention)
    {
        if (Status != DiagramStatus.Active)
        {
            throw new InvalidOperationException("只有活动图可以移入回收站。");
        }

        Status = DiagramStatus.RecycleBin;
        DeletedAt = now;
        PurgeAt = now.Add(retention);
        UpdatedAt = now;
    }

    public void Restore(DateTimeOffset now)
    {
        if (Status != DiagramStatus.RecycleBin)
        {
            throw new InvalidOperationException("只有回收站中的图可以还原。");
        }

        Status = DiagramStatus.Active;
        DeletedAt = null;
        PurgeAt = null;
        UpdatedAt = now;
    }

    public void TransferOwnership(Guid newOwnerId, DateTimeOffset now)
    {
        if (newOwnerId == OwnerId)
        {
            throw new InvalidOperationException("新所有者不能与当前所有者相同。");
        }

        OwnerId = newOwnerId;
        FolderId = null;
        UpdatedAt = now;
    }

    public void SetInitialContentSize(int sizeBytes, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);
        ContentSizeBytes = sizeBytes;
        UpdatedAt = now;
    }

    public void AdvanceVersion(int newVersionNo, int contentSizeBytes, DateTimeOffset now)
    {
        if (newVersionNo != CurrentVersionNo + 1)
        {
            throw new InvalidOperationException("新版本号必须严格递增。");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(contentSizeBytes);
        CurrentVersionNo = newVersionNo;
        ContentSizeBytes = contentSizeBytes;
        UpdatedAt = now;
    }
}

public sealed class DiagramContent
{
    private DiagramContent()
    {
    }

    public DiagramContent(Guid diagramId, string xml, int sizeBytes, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);
        DiagramId = diagramId;
        Xml = xml;
        SizeBytes = sizeBytes;
        UpdatedAt = now;
    }

    public Guid DiagramId { get; private set; }

    public string Xml { get; private set; } = string.Empty;

    public int SizeBytes { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public void Replace(string xml, int sizeBytes, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);
        Xml = xml;
        SizeBytes = sizeBytes;
        UpdatedAt = now;
    }
}

public sealed class DiagramVersion
{
    private DiagramVersion()
    {
    }

    public DiagramVersion(
        Guid id,
        Guid diagramId,
        int versionNo,
        string xml,
        int sizeBytes,
        Guid createdBy,
        DateTimeOffset createdAt,
        int? sourceVersionNo = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(versionNo, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);
        Id = id;
        DiagramId = diagramId;
        VersionNo = versionNo;
        Xml = xml;
        SizeBytes = sizeBytes;
        CreatedBy = createdBy;
        CreatedAt = createdAt;
        SourceVersionNo = sourceVersionNo;
    }

    public Guid Id { get; private set; }

    public Guid DiagramId { get; private set; }

    public int VersionNo { get; private set; }

    public string Xml { get; private set; } = string.Empty;

    public int SizeBytes { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public int? SourceVersionNo { get; private set; }
}
