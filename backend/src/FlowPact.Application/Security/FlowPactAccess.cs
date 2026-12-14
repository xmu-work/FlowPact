namespace FlowPact.Application.Security;

public static class FlowPactRoles
{
    public const string Guest = "Guest";
    public const string User = "User";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = [Guest, User, Admin];
}

public static class FlowPactPermissions
{
    public const string ViewShared = "diagram.view_shared";
    public const string Create = "diagram.create";
    public const string EditOwn = "diagram.edit_own";
    public const string DeleteOwn = "diagram.delete_own";
    public const string Share = "diagram.share";
    public const string Transfer = "diagram.transfer";
    public const string Restore = "diagram.restore";
    public const string EditShared = "diagram.edit_shared";
    public const string UserManage = "admin.user_manage";
    public const string MetadataView = "admin.metadata_view";
    public const string LogView = "admin.log_view";

    public static readonly IReadOnlyList<string> All =
    [
        ViewShared,
        Create,
        EditOwn,
        DeleteOwn,
        Share,
        Transfer,
        Restore,
        EditShared,
        UserManage,
        MetadataView,
        LogView
    ];
}
