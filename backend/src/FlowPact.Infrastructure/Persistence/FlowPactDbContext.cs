using FlowPact.Domain.Entities;
using FlowPact.Application.Security;
using Microsoft.EntityFrameworkCore;

namespace FlowPact.Infrastructure.Persistence;

public sealed class FlowPactDbContext(DbContextOptions<FlowPactDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<Folder> Folders => Set<Folder>();

    public DbSet<Diagram> Diagrams => Set<Diagram>();

    public DbSet<DiagramContent> DiagramContents => Set<DiagramContent>();

    public DbSet<DiagramVersion> DiagramVersions => Set<DiagramVersion>();

    public DbSet<DiagramCollaborator> DiagramCollaborators => Set<DiagramCollaborator>();

    public DbSet<ShareLink> ShareLinks => Set<ShareLink>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureIdentity(modelBuilder);
        ConfigureUsers(modelBuilder);
        ConfigureFolders(modelBuilder);
        ConfigureDiagrams(modelBuilder);
        ConfigureSharing(modelBuilder);
        ConfigureAuditing(modelBuilder);
        SeedIdentity(modelBuilder);
    }

    private static void ConfigureIdentity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(role => role.Code);
            entity.Property(role => role.Code).HasColumnName("code").HasMaxLength(32);
            entity.Property(role => role.Name).HasColumnName("name").HasMaxLength(32);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.ToTable("permissions");
            entity.HasKey(permission => permission.Code);
            entity.Property(permission => permission.Code).HasColumnName("code").HasMaxLength(64);
            entity.Property(permission => permission.Description)
                .HasColumnName("description")
                .HasMaxLength(200);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("role_permissions");
            entity.HasKey(item => new { item.RoleCode, item.PermissionCode });
            entity.Property(item => item.RoleCode).HasColumnName("role_code").HasMaxLength(32);
            entity.Property(item => item.PermissionCode)
                .HasColumnName("permission_code")
                .HasMaxLength(64);
            entity.HasOne<Role>()
                .WithMany(role => role.Permissions)
                .HasForeignKey(item => item.RoleCode)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Permission>()
                .WithMany(permission => permission.Roles)
                .HasForeignKey(item => item.PermissionCode)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("user_roles");
            entity.HasKey(item => item.UserId);
            entity.Property(item => item.UserId).HasColumnName("user_id").HasColumnType("char(36)");
            entity.Property(item => item.RoleCode).HasColumnName("role_code").HasMaxLength(32);
            entity.HasOne<User>()
                .WithOne()
                .HasForeignKey<UserRole>(item => item.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Role>()
                .WithMany()
                .HasForeignKey(item => item.RoleCode)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(item => item.RoleCode);
        });
    }

    private static void ConfigureUsers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(user => user.Username)
                .HasColumnName("username")
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(user => user.DisplayName)
                .HasColumnName("display_name")
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(user => user.PasswordHash)
                .HasColumnName("password_hash")
                .HasMaxLength(512)
                .IsRequired();
            entity.Property(user => user.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .HasMaxLength(16);
            entity.Property(user => user.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(6)");
            entity.Property(user => user.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime(6)");
            entity.HasIndex(user => user.Username).IsUnique();
            entity.HasIndex(user => user.Status);
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.ToTable("user_sessions");
            entity.HasKey(session => session.Id);
            entity.Property(session => session.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(session => session.UserId)
                .HasColumnName("user_id")
                .HasColumnType("char(36)");
            entity.Property(session => session.TokenHash)
                .HasColumnName("token_hash")
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(session => session.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.Property(session => session.ExpiresAt)
                .HasColumnName("expires_at")
                .HasColumnType("datetime(6)");
            entity.Property(session => session.RevokedAt)
                .HasColumnName("revoked_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(session => session.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(session => session.TokenHash).IsUnique();
            entity.HasIndex(session => new { session.UserId, session.ExpiresAt });
        });
    }

    private static void ConfigureFolders(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Folder>(entity =>
        {
            entity.ToTable("folders");
            entity.HasKey(folder => folder.Id);
            entity.Property(folder => folder.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(folder => folder.OwnerId)
                .HasColumnName("owner_id")
                .HasColumnType("char(36)");
            entity.Property(folder => folder.Name)
                .HasColumnName("name")
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(folder => folder.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.Property(folder => folder.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(folder => folder.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(folder => new { folder.OwnerId, folder.Name }).IsUnique();
        });
    }

    private static void ConfigureDiagrams(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Diagram>(entity =>
        {
            entity.ToTable("diagrams");
            entity.HasKey(diagram => diagram.Id);
            entity.Property(diagram => diagram.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(diagram => diagram.OwnerId)
                .HasColumnName("owner_id")
                .HasColumnType("char(36)");
            entity.Property(diagram => diagram.FolderId)
                .HasColumnName("folder_id")
                .HasColumnType("char(36)");
            entity.Property(diagram => diagram.Title)
                .HasColumnName("title")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(diagram => diagram.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .HasMaxLength(16);
            entity.Property(diagram => diagram.CurrentVersionNo)
                .HasColumnName("current_version_no")
                .IsConcurrencyToken();
            entity.Property(diagram => diagram.ContentSizeBytes)
                .HasColumnName("content_size_bytes");
            entity.Property(diagram => diagram.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.Property(diagram => diagram.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("datetime(6)");
            entity.Property(diagram => diagram.DeletedAt)
                .HasColumnName("deleted_at")
                .HasColumnType("datetime(6)");
            entity.Property(diagram => diagram.PurgeAt)
                .HasColumnName("purge_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(diagram => diagram.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Folder>()
                .WithMany()
                .HasForeignKey(diagram => diagram.FolderId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(diagram => new
            {
                diagram.OwnerId,
                diagram.Status,
                diagram.UpdatedAt
            });
            entity.HasIndex(diagram => new
            {
                diagram.OwnerId,
                diagram.FolderId,
                diagram.Status
            });
            entity.HasIndex(diagram => new { diagram.Status, diagram.PurgeAt });
        });

        modelBuilder.Entity<DiagramContent>(entity =>
        {
            entity.ToTable("diagram_contents");
            entity.HasKey(content => content.DiagramId);
            entity.Property(content => content.DiagramId)
                .HasColumnName("diagram_id")
                .HasColumnType("char(36)")
                .ValueGeneratedNever();
            entity.Property(content => content.Xml)
                .HasColumnName("xml")
                .HasColumnType("longtext")
                .IsRequired();
            entity.Property(content => content.SizeBytes).HasColumnName("size_bytes");
            entity.Property(content => content.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<Diagram>()
                .WithOne()
                .HasForeignKey<DiagramContent>(content => content.DiagramId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DiagramVersion>(entity =>
        {
            entity.ToTable("diagram_versions");
            entity.HasKey(version => version.Id);
            entity.Property(version => version.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(version => version.DiagramId)
                .HasColumnName("diagram_id")
                .HasColumnType("char(36)");
            entity.Property(version => version.VersionNo).HasColumnName("version_no");
            entity.Property(version => version.Xml)
                .HasColumnName("xml")
                .HasColumnType("longtext")
                .IsRequired();
            entity.Property(version => version.SizeBytes).HasColumnName("size_bytes");
            entity.Property(version => version.CreatedBy)
                .HasColumnName("created_by")
                .HasColumnType("char(36)");
            entity.Property(version => version.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.Property(version => version.SourceVersionNo)
                .HasColumnName("source_version_no");
            entity.HasOne<Diagram>()
                .WithMany()
                .HasForeignKey(version => version.DiagramId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(version => version.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(version => new { version.DiagramId, version.VersionNo }).IsUnique();
            entity.HasIndex(version => new { version.DiagramId, version.CreatedAt });
        });
    }

    private static void ConfigureSharing(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DiagramCollaborator>(entity =>
        {
            entity.ToTable("diagram_collaborators");
            entity.HasKey(item => new { item.DiagramId, item.UserId });
            entity.Property(item => item.DiagramId)
                .HasColumnName("diagram_id")
                .HasColumnType("char(36)");
            entity.Property(item => item.UserId)
                .HasColumnName("user_id")
                .HasColumnType("char(36)");
            entity.Property(item => item.Permission)
                .HasColumnName("permission")
                .HasConversion<string>()
                .HasMaxLength(16);
            entity.Property(item => item.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.Property(item => item.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<Diagram>()
                .WithMany()
                .HasForeignKey(item => item.DiagramId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(item => item.UserId);
        });

        modelBuilder.Entity<ShareLink>(entity =>
        {
            entity.ToTable("share_links");
            entity.HasKey(link => link.Id);
            entity.Property(link => link.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(link => link.DiagramId)
                .HasColumnName("diagram_id")
                .HasColumnType("char(36)");
            entity.Property(link => link.TokenHash)
                .HasColumnName("token_hash")
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(link => link.ExpiresAt)
                .HasColumnName("expires_at")
                .HasColumnType("datetime(6)");
            entity.Property(link => link.RevokedAt)
                .HasColumnName("revoked_at")
                .HasColumnType("datetime(6)");
            entity.Property(link => link.AccessCount).HasColumnName("access_count");
            entity.Property(link => link.CreatedBy)
                .HasColumnName("created_by")
                .HasColumnType("char(36)");
            entity.Property(link => link.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<Diagram>()
                .WithMany()
                .HasForeignKey(link => link.DiagramId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(link => link.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(link => link.TokenHash).IsUnique();
            entity.HasIndex(link => new { link.DiagramId, link.RevokedAt, link.ExpiresAt });
        });
    }

    private static void ConfigureAuditing(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(log => log.Id);
            entity.Property(log => log.Id).HasColumnName("id").HasColumnType("char(36)");
            entity.Property(log => log.ActorUserId)
                .HasColumnName("actor_user_id")
                .HasColumnType("char(36)");
            entity.Property(log => log.Action)
                .HasColumnName("action")
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(log => log.ObjectType)
                .HasColumnName("object_type")
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(log => log.ObjectId)
                .HasColumnName("object_id")
                .HasMaxLength(64);
            entity.Property(log => log.Detail)
                .HasColumnName("detail")
                .HasColumnType("longtext");
            entity.Property(log => log.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("datetime(6)");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(log => log.ActorUserId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(log => new { log.ActorUserId, log.CreatedAt });
            entity.HasIndex(log => new
            {
                log.ObjectType,
                log.ObjectId,
                log.CreatedAt
            });
            entity.HasIndex(log => log.CreatedAt);
        });
    }

    private static void SeedIdentity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Permission>().HasData(
            new Permission(FlowPactPermissions.ViewShared, "查看有效分享链接中的图"),
            new Permission(FlowPactPermissions.Create, "创建图"),
            new Permission(FlowPactPermissions.EditOwn, "编辑自己的图"),
            new Permission(FlowPactPermissions.DeleteOwn, "删除自己的图"),
            new Permission(FlowPactPermissions.Share, "管理分享链接"),
            new Permission(FlowPactPermissions.Transfer, "转交图所有权"),
            new Permission(FlowPactPermissions.Restore, "还原图"),
            new Permission(FlowPactPermissions.EditShared, "编辑他人授予编辑权的图"),
            new Permission(FlowPactPermissions.UserManage, "管理用户与角色"),
            new Permission(FlowPactPermissions.MetadataView, "查看全站图元数据"),
            new Permission(FlowPactPermissions.LogView, "查看操作日志"));

        modelBuilder.Entity<Role>().HasData(
            new Role(FlowPactRoles.Guest, "访客"),
            new Role(FlowPactRoles.User, "注册用户"),
            new Role(FlowPactRoles.Admin, "系统管理员"));

        modelBuilder.Entity<RolePermission>().HasData(
            new RolePermission(FlowPactRoles.Guest, FlowPactPermissions.ViewShared),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.Create),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.EditOwn),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.DeleteOwn),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.Share),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.Transfer),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.Restore),
            new RolePermission(FlowPactRoles.User, FlowPactPermissions.EditShared),
            new RolePermission(FlowPactRoles.Admin, FlowPactPermissions.Create),
            new RolePermission(FlowPactRoles.Admin, FlowPactPermissions.EditOwn),
            new RolePermission(FlowPactRoles.Admin, FlowPactPermissions.DeleteOwn),
            new RolePermission(FlowPactRoles.Admin, FlowPactPermissions.UserManage),
            new RolePermission(FlowPactRoles.Admin, FlowPactPermissions.MetadataView),
            new RolePermission(FlowPactRoles.Admin, FlowPactPermissions.LogView));
    }
}
