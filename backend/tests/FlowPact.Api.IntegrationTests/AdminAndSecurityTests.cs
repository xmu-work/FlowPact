using System.Net;
using System.Text.Json;
using FlowPact.Application.Abstractions;
using FlowPact.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Api.IntegrationTests;

[Collection(MySqlApiCollection.Name)]
public sealed class AdminAndSecurityTests(MySqlApiFactory factory)
{
    [Fact]
    public async Task Changing_password_keeps_current_session_and_revokes_old_password_and_other_sessions()
    {
        using var currentClient = ApiTestClient.Create(factory);
        using var otherClient = ApiTestClient.Create(factory);
        var managed = await CreateUserAsync("password");
        var (_, currentCookie, _) = await ApiTestClient.LoginAsync(
            currentClient,
            managed.Username,
            managed.Password);
        var (_, otherCookie, _) = await ApiTestClient.LoginAsync(
            otherClient,
            managed.Username,
            managed.Password);

        var wrongCurrent = await SendJsonAsync(
            currentClient,
            HttpMethod.Put,
            "/api/auth/password",
            currentCookie,
            new { currentPassword = "wrong-password", newPassword = "new-password-123" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongCurrent.StatusCode);

        var changed = await SendJsonAsync(
            currentClient,
            HttpMethod.Put,
            "/api/auth/password",
            currentCookie,
            new { currentPassword = managed.Password, newPassword = "new-password-123" });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await currentClient.SendAsync(
                ApiTestClient.Request(HttpMethod.Get, "/api/auth/me", currentCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await otherClient.SendAsync(
                ApiTestClient.Request(HttpMethod.Get, "/api/auth/me", otherCookie))).StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiTestClient.LoginAsync(
                currentClient,
                managed.Username,
                managed.Password)).Response.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiTestClient.LoginAsync(
                currentClient,
                managed.Username,
                "new-password-123"))
                .Response.StatusCode);
    }

    [Fact]
    public async Task Admin_can_create_search_reset_disable_and_resume_managed_users()
    {
        using var adminClient = ApiTestClient.Create(factory);
        using var userClient = ApiTestClient.Create(factory);
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(
            adminClient,
            "admin",
            "admin123");
        var username = $"managed-{Guid.NewGuid():N}"[..28];

        var regularUserLogin = await ApiTestClient.LoginAsync(userClient, "user", "user123");
        var userCannotList = await userClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                "/api/admin/users",
                regularUserLogin.Cookie));
        Assert.Equal(HttpStatusCode.Forbidden, userCannotList.StatusCode);

        var create = await SendJsonAsync(
            adminClient,
            HttpMethod.Post,
            "/api/admin/users",
            adminCookie,
            new
            {
                username,
                displayName = "受管用户",
                password = "managed-password-123",
                role = "User"
            });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await ApiTestClient.ReadAsync<AdminUserResponse>(create);
        Assert.Equal(username, created.Username);
        Assert.Equal("User", created.Role);
        Assert.Equal("Active", created.Status);

        var duplicate = await SendJsonAsync(
            adminClient,
            HttpMethod.Post,
            "/api/admin/users",
            adminCookie,
            new
            {
                username,
                displayName = "重复用户",
                password = "managed-password-123",
                role = "User"
            });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var listResponse = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/admin/users?search={Uri.EscapeDataString(username)}&page=1&pageSize=20",
                adminCookie));
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await ApiTestClient.ReadAsync<AdminUserPageResponse>(listResponse);
        Assert.Single(list.Items, item => item.Id == created.Id);

        var (managedLogin, managedCookie, _) = await ApiTestClient.LoginAsync(
            userClient,
            username,
            "managed-password-123");
        Assert.Equal(HttpStatusCode.OK, managedLogin.StatusCode);

        var reset = await SendJsonAsync(
            adminClient,
            HttpMethod.Post,
            $"/api/admin/users/{created.Id}/reset-password",
            adminCookie,
            new { newPassword = "reset-password-123" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await userClient.SendAsync(
                ApiTestClient.Request(HttpMethod.Get, "/api/auth/me", managedCookie))).StatusCode);

        var (newLogin, newCookie, _) = await ApiTestClient.LoginAsync(
            userClient,
            username,
            "reset-password-123");
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        var disable = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            $"/api/admin/users/{created.Id}/status",
            adminCookie,
            new { status = "Disabled" });
        Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await userClient.SendAsync(
                ApiTestClient.Request(HttpMethod.Get, "/api/auth/me", newCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiTestClient.LoginAsync(userClient, username, "reset-password-123"))
                .Response.StatusCode);

        var enable = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            $"/api/admin/users/{created.Id}/status",
            adminCookie,
            new { status = "Active" });
        Assert.Equal(HttpStatusCode.NoContent, enable.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiTestClient.LoginAsync(userClient, username, "reset-password-123"))
                .Response.StatusCode);
    }

    [Fact]
    public async Task Fixed_roles_and_assignments_cannot_fill_matrix_blanks_and_changes_take_effect_immediately()
    {
        using var adminClient = ApiTestClient.Create(factory);
        using var userClient = ApiTestClient.Create(factory);
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(
            adminClient,
            "admin",
            "admin123");
        var username = $"role-{Guid.NewGuid():N}"[..26];
        var created = await ApiTestClient.ReadAsync<AdminUserResponse>(
            await SendJsonAsync(
                adminClient,
                HttpMethod.Post,
                "/api/admin/users",
                adminCookie,
                new
                {
                    username,
                    displayName = "角色测试",
                    password = "managed-password-123",
                    role = "User"
                }));

        var rolesResponse = await adminClient.SendAsync(
            ApiTestClient.Request(HttpMethod.Get, "/api/admin/roles", adminCookie));
        Assert.Equal(HttpStatusCode.OK, rolesResponse.StatusCode);
        var roles = await ApiTestClient.ReadAsync<List<RoleResponse>>(rolesResponse);
        Assert.Equal(["Admin", "Guest", "User"], roles.Select(role => role.Code).Order());
        var userRole = roles.Single(role => role.Code == "User");
        Assert.Equal(7, userRole.Permissions.Length);

        var fillBlank = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            "/api/admin/roles/Admin/permissions",
            adminCookie,
            new { permissions = new[] { "diagram.create", "diagram.share" } });
        Assert.Equal(HttpStatusCode.BadRequest, fillBlank.StatusCode);
        var unknownPermission = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            "/api/admin/roles/User/permissions",
            adminCookie,
            new { permissions = new[] { "diagram.create", "diagram.public" } });
        Assert.Equal(HttpStatusCode.BadRequest, unknownPermission.StatusCode);

        var reducedPermissions = userRole.Permissions
            .Where(permission => permission != "diagram.share")
            .ToArray();
        var reduce = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            "/api/admin/roles/User/permissions",
            adminCookie,
            new { permissions = reducedPermissions });
        Assert.Equal(HttpStatusCode.OK, reduce.StatusCode);

        var (_, userCookie, _) = await ApiTestClient.LoginAsync(
            userClient,
            username,
            "managed-password-123");
        var reducedSession = await GetJsonAsync<UserSessionResponse>(
            userClient,
            "/api/auth/me",
            userCookie);
        Assert.DoesNotContain("diagram.share", reducedSession.Permissions);

        var restore = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            "/api/admin/roles/User/permissions",
            adminCookie,
            new { permissions = userRole.Permissions });
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        var restoredSession = await GetJsonAsync<UserSessionResponse>(
            userClient,
            "/api/auth/me",
            userCookie);
        Assert.Contains("diagram.share", restoredSession.Permissions);

        var assignAdmin = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            $"/api/admin/users/{created.Id}/role",
            adminCookie,
            new { role = "Admin" });
        Assert.Equal(HttpStatusCode.OK, assignAdmin.StatusCode);
        var promoted = await GetJsonAsync<UserSessionResponse>(
            userClient,
            "/api/auth/me",
            userCookie);
        Assert.Equal("Admin", promoted.Role);
        Assert.Contains("admin.user_manage", promoted.Permissions);
        Assert.DoesNotContain("diagram.share", promoted.Permissions);

        var assignGuest = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            $"/api/admin/users/{created.Id}/role",
            adminCookie,
            new { role = "Guest" });
        Assert.Equal(HttpStatusCode.BadRequest, assignGuest.StatusCode);
        var restoreUser = await SendJsonAsync(
            adminClient,
            HttpMethod.Put,
            $"/api/admin/users/{created.Id}/role",
            adminCookie,
            new { role = "User" });
        Assert.Equal(HttpStatusCode.OK, restoreUser.StatusCode);
    }

    [Fact]
    public async Task Audit_logs_are_filterable_redacted_and_admin_metadata_never_loads_content()
    {
        using var adminClient = ApiTestClient.Create(factory);
        using var userClient = ApiTestClient.Create(factory);
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(
            adminClient,
            "admin",
            "admin123");
        var (_, userCookie, _) = await ApiTestClient.LoginAsync(
            userClient,
            "user",
            "user123");
        var marker = $"audit-{Guid.NewGuid():N}"[..24];
        var title = $"审计图-{marker}";

        var createUser = await SendJsonAsync(
            adminClient,
            HttpMethod.Post,
            "/api/admin/users",
            adminCookie,
            new
            {
                username = marker,
                displayName = "审计测试用户",
                password = "audit-password-123",
                role = "User"
            });
        Assert.Equal(HttpStatusCode.Created, createUser.StatusCode);

        var diagramResponse = await SendJsonAsync(
            userClient,
            HttpMethod.Post,
            "/api/diagrams",
            userCookie,
            new { title, folderId = (Guid?)null });
        var diagram = await ApiTestClient.ReadAsync<DiagramResponse>(diagramResponse);
        const string secretXml = "<mxfile><diagram>audit-content-must-not-log</diagram></mxfile>";
        Assert.Equal(
            HttpStatusCode.OK,
            (await SendJsonAsync(
                userClient,
                HttpMethod.Put,
                $"/api/diagrams/{diagram.Id}/content",
                userCookie,
                new { content = secretXml, baseVersionNo = 1 })).StatusCode);

        var logsResponse = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/admin/logs?objectType=User&action=user.create&search={Uri.EscapeDataString(marker)}",
                adminCookie));
        Assert.Equal(HttpStatusCode.OK, logsResponse.StatusCode);
        var logsBody = await logsResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("audit-password-123", logsBody, StringComparison.Ordinal);
        Assert.DoesNotContain(secretXml, logsBody, StringComparison.Ordinal);
        var logs = await ApiTestClient.ReadAsync<AuditLogPageResponse>(logsResponse);
        Assert.Contains(logs.Items, item => item.Action == "user.create");

        var userLogs = await userClient.SendAsync(
            ApiTestClient.Request(HttpMethod.Get, "/api/admin/logs", userCookie));
        Assert.Equal(HttpStatusCode.Forbidden, userLogs.StatusCode);

        var metadataResponse = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/admin/diagrams?search={Uri.EscapeDataString(title)}",
                adminCookie));
        Assert.Equal(HttpStatusCode.OK, metadataResponse.StatusCode);
        var metadataBody = await metadataResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"content\"", metadataBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"xml\"", metadataBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"versions\"", metadataBody, StringComparison.OrdinalIgnoreCase);
        var metadata = await ApiTestClient.ReadAsync<AdminDiagramPageResponse>(metadataResponse);
        Assert.Single(metadata.Items, item => item.Id == diagram.Id);

        var directContent = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/content",
                adminCookie));
        Assert.Equal(HttpStatusCode.NotFound, directContent.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        var auditRows = await db.AuditLogs
            .Where(log => log.ObjectId == diagram.Id.ToString())
            .Select(log => log.Detail)
            .ToListAsync();
        Assert.NotEmpty(auditRows);
        Assert.All(auditRows, detail =>
        {
            Assert.DoesNotContain(secretXml, detail, StringComparison.Ordinal);
            Assert.DoesNotContain("Password", detail, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static Task<HttpResponseMessage> SendJsonAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string cookie,
        object body)
    {
        return client.SendAsync(ApiTestClient.Request(method, path, cookie, body));
    }

    private static async Task<T> GetJsonAsync<T>(
        HttpClient client,
        string path,
        string cookie)
    {
        var response = await client.SendAsync(
            ApiTestClient.Request(HttpMethod.Get, path, cookie));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiTestClient.ReadAsync<T>(response);
    }

    private async Task<ManagedUser> CreateUserAsync(string prefix)
    {
        var username = $"{prefix}-{Guid.NewGuid():N}"[..30];
        const string password = "initial-password-123";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var now = clock.UtcNow;
            var user = FlowPact.Domain.Entities.User.Create(
                Guid.CreateVersion7(),
                username,
                "密码安全测试",
                hasher.Hash(password),
                now);
            db.Users.Add(user);
            db.UserRoles.Add(new FlowPact.Domain.Entities.UserRole(user.Id, "User"));
            await db.SaveChangesAsync();
        }

        return new ManagedUser(username, password);
    }

    private sealed record ManagedUser(string Username, string Password);

    private sealed record AdminUserResponse(
        Guid Id,
        string Username,
        string DisplayName,
        string Role,
        string Status);

    private sealed record AdminUserPageResponse(
        IReadOnlyList<AdminUserResponse> Items,
        int Page,
        int PageSize,
        int Total);

    private sealed record RoleResponse(string Code, string Name, string[] Permissions);

    private sealed record UserSessionResponse(string Role, string[] Permissions);

    private sealed record DiagramResponse(Guid Id, string Title);

    private sealed record AuditLogPageResponse(IReadOnlyList<AuditLogResponse> Items);

    private sealed record AuditLogResponse(string Action);

    private sealed record AdminDiagramPageResponse(IReadOnlyList<AdminDiagramResponse> Items);

    private sealed record AdminDiagramResponse(Guid Id, string Title);
}
