using System.Net;
using System.Net.Http.Json;
using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using FlowPact.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Api.IntegrationTests;

[Collection(MySqlApiCollection.Name)]
public sealed class AuthAndDiagramTests(MySqlApiFactory factory)
{
    private static readonly string[] UserPermissions =
    [
        "diagram.create",
        "diagram.edit_own",
        "diagram.delete_own",
        "diagram.share",
        "diagram.transfer",
        "diagram.restore",
        "diagram.edit_shared"
    ];

    private static readonly string[] AdminPermissions =
    [
        "diagram.create",
        "diagram.edit_own",
        "diagram.delete_own",
        "admin.user_manage",
        "admin.metadata_view",
        "admin.log_view"
    ];

    private static readonly string[] GuestPermissions = ["diagram.view_shared"];

    private static readonly string[] AllPermissions =
    [
        "diagram.view_shared",
        "diagram.create",
        "diagram.edit_own",
        "diagram.delete_own",
        "diagram.share",
        "diagram.transfer",
        "diagram.restore",
        "diagram.edit_shared",
        "admin.user_manage",
        "admin.metadata_view",
        "admin.log_view"
    ];

    [Fact]
    public async Task Login_refresh_and_logout_invalidate_the_old_session()
    {
        using var client = ApiTestClient.Create(factory);

        var anonymous = await client.GetAsync("/api/diagrams");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (login, cookie, body) = await ApiTestClient.LoginAsync(client, "user", "user123");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.NotEmpty(cookie);
        Assert.True(login.Headers.TryGetValues("Set-Cookie", out var cookies));
        Assert.Contains("httponly", cookies.Single(), StringComparison.OrdinalIgnoreCase);

        using var session = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal("User", session.RootElement.GetProperty("role").GetString());
        Assert.Equal(
            UserPermissions.Order(),
            session.RootElement.GetProperty("permissions")
                .EnumerateArray()
                .Select(value => value.GetString()!)
                .Order());

        var currentUserResponse = await client.SendAsync(
            ApiTestClient.Request(HttpMethod.Get, "/api/auth/me", cookie));
        Assert.Equal(HttpStatusCode.OK, currentUserResponse.StatusCode);

        var logoutResponse = await client.SendAsync(
            ApiTestClient.Request(HttpMethod.Post, "/api/auth/logout", cookie));
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var replayResponse = await client.SendAsync(
            ApiTestClient.Request(HttpMethod.Get, "/api/diagrams", cookie));
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);
    }

    [Fact]
    public async Task Invalid_credentials_return_the_same_generic_response()
    {
        using var client = ApiTestClient.Create(factory);

        var unknown = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { username = "missing-user", password = "wrong" });
        var wrong = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { username = "user", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        using var unknownProblem = System.Text.Json.JsonDocument.Parse(
            await unknown.Content.ReadAsStringAsync());
        using var wrongProblem = System.Text.Json.JsonDocument.Parse(
            await wrong.Content.ReadAsStringAsync());
        foreach (var property in new[] { "title", "status", "code" })
        {
            Assert.Equal(
                unknownProblem.RootElement.GetProperty(property).ToString(),
                wrongProblem.RootElement.GetProperty(property).ToString());
        }
    }

    [Fact]
    public async Task Disabled_account_returns_the_same_generic_login_error()
    {
        using var client = ApiTestClient.Create(factory);
        var username = $"disabled-{Guid.NewGuid():N}";

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var now = DateTimeOffset.UtcNow;
            var user = User.Create(
                Guid.CreateVersion7(),
                username,
                "停用测试账号",
                hasher.Hash("disabled-password"),
                now);
            user.Disable(now);
            db.Add(user);
            db.UserRoles.Add(new UserRole(user.Id, "User"));
            await db.SaveChangesAsync();
        }

        var disabled = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { username, password = "disabled-password" });
        var missing = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { username = $"missing-{Guid.NewGuid():N}", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        using var disabledProblem = System.Text.Json.JsonDocument.Parse(
            await disabled.Content.ReadAsStringAsync());
        using var missingProblem = System.Text.Json.JsonDocument.Parse(
            await missing.Content.ReadAsStringAsync());
        Assert.Equal(
            missingProblem.RootElement.GetProperty("code").GetString(),
            disabledProblem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Seeded_role_permissions_match_the_boundary_matrix()
    {
        using var client = ApiTestClient.Create(factory);
        var (response, _, body) = await ApiTestClient.LoginAsync(client, "admin", "admin123");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal("Admin", json.RootElement.GetProperty("role").GetString());
        Assert.Equal(
            AdminPermissions.Order(),
            json.RootElement.GetProperty("permissions")
                .EnumerateArray()
                .Select(value => value.GetString()!)
                .Order());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        Assert.Equal(
            ["Admin", "Guest", "User"],
            await db.Roles.OrderBy(role => role.Code).Select(role => role.Code).ToListAsync());
        Assert.Equal(
            AllPermissions.Order(),
            await db.Permissions
                .OrderBy(permission => permission.Code)
                .Select(permission => permission.Code)
                .ToListAsync());

        var assignments = await db.RolePermissions
            .AsNoTracking()
            .ToListAsync();
        Assert.Equal(
            GuestPermissions,
            assignments
                .Where(item => item.RoleCode == "Guest")
                .Select(item => item.PermissionCode)
                .Order());
        Assert.Equal(
            UserPermissions.Order(),
            assignments
                .Where(item => item.RoleCode == "User")
                .Select(item => item.PermissionCode)
                .Order());
        Assert.Equal(
            AdminPermissions.Order(),
            assignments
                .Where(item => item.RoleCode == "Admin")
                .Select(item => item.PermissionCode)
                .Order());
    }

    [Fact]
    public async Task Owner_can_create_read_save_and_round_trip_raw_xml()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");

        var create = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                "/api/diagrams",
                cookie,
                new { title = $"XML 往返 {Guid.NewGuid():N}", folderId = (string?)null }));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await ApiTestClient.ReadAsync<DiagramResponse>(create);
        Assert.Equal(1, created.CurrentVersionNo);

        var initial = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{created.Id}/content",
                cookie));
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);
        Assert.Equal(1, (await System.Text.Json.JsonDocument.ParseAsync(
            await initial.Content.ReadAsStreamAsync()))
            .RootElement.GetProperty("currentVersionNo").GetInt32());

        const string rawXml =
            "  <mxfile host=\"FlowPact\">\r\n  <diagram id=\"a&amp;b\"><![CDATA[保留空白与顺序]]></diagram>\n</mxfile>  ";
        var save = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Put,
                $"/api/diagrams/{created.Id}/content",
                cookie,
                new { content = rawXml, baseVersionNo = 1 }));
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        var saved = await ApiTestClient.ReadAsync<ContentResponse>(save);
        Assert.Equal(2, saved.CurrentVersionNo);
        Assert.Equal(rawXml, saved.Content);

        var reread = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{created.Id}/content",
                cookie));
        Assert.Equal(HttpStatusCode.OK, reread.StatusCode);
        var rereadContent = await ApiTestClient.ReadAsync<ContentResponse>(reread);
        Assert.Equal(rawXml, rereadContent.Content);
        Assert.Equal(2, rereadContent.CurrentVersionNo);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        var snapshots = await db.DiagramVersions
            .Where(version => version.DiagramId == created.Id)
            .OrderBy(version => version.VersionNo)
            .Select(version => new { version.VersionNo, version.Xml })
            .ToListAsync();
        Assert.Equal([1, 2], snapshots.Select(snapshot => snapshot.VersionNo));
        Assert.Equal(rawXml, snapshots[1].Xml);
    }

    [Fact]
    public async Task Five_mb_content_is_stored_without_xml_parsing_or_rewriting()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var diagram = await CreateDiagramAsync(client, cookie);
        var fiveMbButNotXml = new string('x', 5 * 1024 * 1024);

        var save = await SaveAsync(client, cookie, diagram.Id, 1, fiveMbButNotXml);
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);

        var current = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/content",
                cookie));
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        var content = await ApiTestClient.ReadAsync<ContentResponse>(current);
        Assert.Equal(fiveMbButNotXml, content.Content);
        Assert.Equal(5 * 1024 * 1024, content.Content.Length);
    }

    [Fact]
    public async Task List_search_paging_scope_and_summary_cover_only_the_current_users_active_diagrams()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var prefix = $"搜索-{Guid.NewGuid():N}";
        await CreateNamedDiagramAsync(client, cookie, $"{prefix}-B");
        await CreateNamedDiagramAsync(client, cookie, $"{prefix}-A");
        var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var firstPage = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams?scope=owned&search={Uri.EscapeDataString(prefix)}&createdFrom={today}&createdTo={today}&sort=title_asc&page=1&pageSize=1",
                cookie));
        Assert.Equal(HttpStatusCode.OK, firstPage.StatusCode);
        var page = await ApiTestClient.ReadAsync<PagedDiagramResponse>(firstPage);
        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
        Assert.EndsWith("-A", page.Items[0].Title, StringComparison.Ordinal);

        var shared = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams?scope=shared&search={Uri.EscapeDataString(prefix)}",
                cookie));
        var sharedPage = await ApiTestClient.ReadAsync<PagedDiagramResponse>(shared);
        Assert.Empty(sharedPage.Items);

        var summaryResponse = await client.SendAsync(
            ApiTestClient.Request(HttpMethod.Get, "/api/diagrams/summary", cookie));
        Assert.Equal(HttpStatusCode.OK, summaryResponse.StatusCode);
        var summary = await ApiTestClient.ReadAsync<SummaryResponse>(summaryResponse);
        Assert.True(summary.OwnedCount >= 2);
        Assert.Equal(0, summary.SharedCount);
    }

    [Fact]
    public async Task Empty_title_is_rejected_with_a_stable_validation_problem()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");

        var response = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                "/api/diagrams",
                cookie,
                new { title = "   ", folderId = (string?)null }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = System.Text.Json.JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_FAILED", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Stale_save_returns_conflict_without_overwriting()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var diagram = await CreateDiagramAsync(client, cookie);

        var first = await SaveAsync(client, cookie, diagram.Id, 1, "<mxfile>first</mxfile>");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var stale = await SaveAsync(client, cookie, diagram.Id, 1, "<mxfile>stale</mxfile>");
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var problem = System.Text.Json.JsonDocument.Parse(
            await stale.Content.ReadAsStringAsync());
        Assert.Equal(
            "DIAGRAM_VERSION_CONFLICT",
            problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(2, problem.RootElement.GetProperty("currentVersionNo").GetInt32());

        var current = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/content",
                cookie));
        var body = await ApiTestClient.ReadAsync<ContentResponse>(current);
        Assert.Equal("<mxfile>first</mxfile>", body.Content);
    }

    [Fact]
    public async Task Concurrent_saves_with_the_same_base_version_allow_only_one_winner()
    {
        using var firstClient = ApiTestClient.Create(factory);
        using var secondClient = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(firstClient, "user", "user123");
        var diagram = await CreateDiagramAsync(firstClient, cookie);

        var saves = await Task.WhenAll(
            SaveAsync(firstClient, cookie, diagram.Id, 1, "<mxfile>writer-a</mxfile>"),
            SaveAsync(secondClient, cookie, diagram.Id, 1, "<mxfile>writer-b</mxfile>"));

        Assert.Single(saves, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(saves, response => response.StatusCode == HttpStatusCode.Conflict);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        Assert.Equal(
            2,
            await db.DiagramVersions.CountAsync(version => version.DiagramId == diagram.Id));
    }

    [Fact]
    public async Task Saving_21_versions_keeps_only_the_latest_20_snapshots()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var diagram = await CreateDiagramAsync(client, cookie);

        for (var version = 1; version <= 20; version++)
        {
            var save = await SaveAsync(
                client,
                cookie,
                diagram.Id,
                version,
                $"<mxfile version=\"{version + 1}\" />");
            Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        var snapshotVersions = await db.DiagramVersions
            .Where(version => version.DiagramId == diagram.Id)
            .OrderBy(version => version.VersionNo)
            .Select(version => version.VersionNo)
            .ToListAsync();

        Assert.Equal(Enumerable.Range(2, 20), snapshotVersions);
    }

    [Fact]
    public async Task Admin_cannot_read_or_save_another_users_diagram()
    {
        using var userClient = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, userCookie, _) = await ApiTestClient.LoginAsync(userClient, "user", "user123");
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(adminClient, "admin", "admin123");
        var diagram = await CreateDiagramAsync(userClient, userCookie);

        var content = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/content",
                adminCookie));
        Assert.Equal(HttpStatusCode.NotFound, content.StatusCode);

        var save = await SaveAsync(adminClient, adminCookie, diagram.Id, 1, "<mxfile>admin</mxfile>");
        Assert.Equal(HttpStatusCode.NotFound, save.StatusCode);
    }

    [Fact]
    public async Task Oversized_content_returns_413_without_changing_the_diagram()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var diagram = await CreateDiagramAsync(client, cookie);
        var oversized = new string('x', 5 * 1024 * 1024 + 1);

        var save = await SaveAsync(client, cookie, diagram.Id, 1, oversized);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, save.StatusCode);

        var current = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/content",
                cookie));
        var content = await ApiTestClient.ReadAsync<ContentResponse>(current);
        Assert.Equal(1, content.CurrentVersionNo);
    }

    private static async Task<DiagramResponse> CreateDiagramAsync(HttpClient client, string cookie)
    {
        return await CreateNamedDiagramAsync(client, cookie, $"图 {Guid.NewGuid():N}");
    }

    private static async Task<DiagramResponse> CreateNamedDiagramAsync(
        HttpClient client,
        string cookie,
        string title)
    {
        var response = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                "/api/diagrams",
                cookie,
                new { title, folderId = (string?)null }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ApiTestClient.ReadAsync<DiagramResponse>(response);
    }

    private static Task<HttpResponseMessage> SaveAsync(
        HttpClient client,
        string cookie,
        Guid diagramId,
        int baseVersionNo,
        string content)
    {
        return client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Put,
                $"/api/diagrams/{diagramId}/content",
                cookie,
                new { content, baseVersionNo }));
    }

    private sealed record DiagramResponse(
        Guid Id,
        string Title,
        string OwnerId,
        int CurrentVersionNo);

    private sealed record ContentResponse(
        Guid DiagramId,
        string Content,
        int CurrentVersionNo,
        DateTimeOffset UpdatedAt);

    private sealed record PagedDiagramResponse(
        IReadOnlyList<DiagramResponse> Items,
        int Page,
        int PageSize,
        int Total);

    private sealed record SummaryResponse(
        int OwnedCount,
        int SharedCount,
        int UpdatedTodayCount,
        DateTimeOffset? LastUpdatedAt);
}
