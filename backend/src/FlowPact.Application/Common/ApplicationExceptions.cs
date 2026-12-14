namespace FlowPact.Application.Common;

public abstract class FlowPactApplicationException(string code, string message)
    : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class ValidationFailedException : FlowPactApplicationException
{
    public ValidationFailedException(string message, IReadOnlyDictionary<string, string[]>? errors = null)
        : base("VALIDATION_FAILED", message)
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }
}

public sealed class AuthenticationFailedException()
    : FlowPactApplicationException("AUTH_INVALID_CREDENTIALS", "账号或密码不正确。");

public sealed class ResourceNotFoundException(string resourceName)
    : FlowPactApplicationException("RESOURCE_NOT_FOUND", $"{resourceName}不存在。");

public sealed class PermissionDeniedException()
    : FlowPactApplicationException("PERMISSION_DENIED", "无权执行此操作。");

public sealed class DiagramVersionConflictException(int currentVersionNo)
    : FlowPactApplicationException("DIAGRAM_VERSION_CONFLICT", "图版本已更新。")
{
    public int CurrentVersionNo { get; } = currentVersionNo;
}

public sealed class ContentTooLargeException(int maximumBytes)
    : FlowPactApplicationException(
        "CONTENT_TOO_LARGE",
        $"图内容不能超过 {maximumBytes / 1024 / 1024} MB。");

public sealed class ShareLinkInactiveException()
    : FlowPactApplicationException(
        "SHARE_LINK_INACTIVE",
        "分享链接已过期或已撤销。");
