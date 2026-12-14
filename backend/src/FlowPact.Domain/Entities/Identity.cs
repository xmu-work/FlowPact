namespace FlowPact.Domain.Entities;

public sealed class Role
{
    private Role()
    {
    }

    public Role(string code, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Code = code;
        Name = name;
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public ICollection<RolePermission> Permissions { get; } = [];
}

public sealed class Permission
{
    private Permission()
    {
    }

    public Permission(string code, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Code = code;
        Description = description;
    }

    public string Code { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public ICollection<RolePermission> Roles { get; } = [];
}

public sealed class RolePermission(string roleCode, string permissionCode)
{
    public string RoleCode { get; private set; } = roleCode;

    public string PermissionCode { get; private set; } = permissionCode;
}

public sealed class UserRole(Guid userId, string roleCode)
{
    public Guid UserId { get; private set; } = userId;

    public string RoleCode { get; private set; } = roleCode;

    public void ChangeRole(string roleCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roleCode);
        RoleCode = roleCode;
    }
}
