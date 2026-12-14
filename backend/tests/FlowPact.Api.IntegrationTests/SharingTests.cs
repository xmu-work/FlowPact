using System.Net;
using System.Text.Json;
using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using FlowPact.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Api.IntegrationTests;

[Collection(MySqlApiCollection.Name)]
public sealed class SharingTests(MySqlApiFactory factory)
{
    [Fact]
    public async Task Share_link_is_hashed_read_only_counted_and_revoked_immediately()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var guestClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var diagram = await CreateDiagramAsync(ownerClient, ownerCookie, $"分享-{Guid.NewGuid():N}");
        const string content = "  <mxfile>guest-view &amp;\n</mxfile>  ";
        Assert.Equal(
            HttpStatusCode.OK,
            (await SaveAsync(ownerClient, ownerCookie, diagram.Id, 1, content)).StatusCode);

        var createResponse = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/share-links",
            ownerCookie,
            new { expiresAt = (DateTimeOffset?)null });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await ApiTestClient.ReadAsync<ShareLinkCreatedResponse>(createResponse);
        Assert.NotEmpty(created.Token);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            var stored = await db.ShareLinks.SingleAsync(link => link.Id == created.Id);
            Assert.NotEqual(created.Token, stored.TokenHash);
            Assert.Equal(64, stored.TokenHash.Length);
            Assert.DoesNotContain(created.Token, stored.TokenHash, StringComparison.Ordinal);
        }

        var sharingJson = await ownerClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/sharing",
                ownerCookie));
        var sharingBody = await sharingJson.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, sharingJson.StatusCode);
        Assert.DoesNotContain(created.Token, sharingBody, StringComparison.Ordinal);

        var guestResponses = await Task.WhenAll(
            Enumerable.Range(0, 3).Select(_ =>
                guestClient.GetAsync($"/api/shared/{Uri.EscapeDataString(created.Token)}")));
        foreach (var response in guestResponses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Contains(
                "no-cache",
                response.Headers.Pragma.Select(value => value.Name),
                StringComparer.OrdinalIgnoreCase);
            var guestView = await ApiTestClient.ReadAsync<SharedDiagramResponse>(response);
            Assert.Equal(diagram.Title, guestView.Title);
            Assert.Equal(content, guestView.Content);
            Assert.Equal(2, guestView.CurrentVersionNo);
        }

        var sharingAfterAccess = await GetJsonAsync<SharingResponse>(
            ownerClient,
            $"/api/diagrams/{diagram.Id}/sharing",
            ownerCookie);
        var linkStatus = Assert.Single(sharingAfterAccess.Links);
        Assert.Equal("Active", linkStatus.Status);
        Assert.Equal(3, linkStatus.AccessCount);

        var revoke = await ownerClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Delete,
                $"/api/diagrams/{diagram.Id}/share-links/{created.Id}",
                ownerCookie));
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);

        var afterRevoke = await guestClient.GetAsync(
            $"/api/shared/{Uri.EscapeDataString(created.Token)}");
        Assert.Equal(HttpStatusCode.Gone, afterRevoke.StatusCode);
        Assert.True(afterRevoke.Headers.CacheControl?.NoStore);
        await AssertProblemCodeAsync(afterRevoke, "SHARE_LINK_INACTIVE");

        var malformed = await guestClient.GetAsync("/api/shared/not-a-real-token");
        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
        Assert.True(malformed.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Expired_share_link_is_rejected_without_cache_and_admin_cannot_manage_sharing()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var guestClient = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(adminClient, "admin", "admin123");
        var diagram = await CreateDiagramAsync(ownerClient, ownerCookie, $"过期-{Guid.NewGuid():N}");
        var create = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/share-links",
            ownerCookie,
            new { expiresAt = DateTimeOffset.UtcNow.AddHours(1) });
        var link = await ApiTestClient.ReadAsync<ShareLinkCreatedResponse>(create);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            await db.ShareLinks
                .Where(item => item.Id == link.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        var expired = await guestClient.GetAsync(
            $"/api/shared/{Uri.EscapeDataString(link.Token)}");
        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        Assert.True(expired.Headers.CacheControl?.NoStore);
        await AssertProblemCodeAsync(expired, "SHARE_LINK_INACTIVE");

        var adminOwn = await CreateDiagramAsync(adminClient, adminCookie, $"Admin分享-{Guid.NewGuid():N}");
        var adminGenerate = await SendJsonAsync(
            adminClient,
            HttpMethod.Post,
            $"/api/diagrams/{adminOwn.Id}/share-links",
            adminCookie,
            new { expiresAt = (DateTimeOffset?)null });
        Assert.Equal(HttpStatusCode.Forbidden, adminGenerate.StatusCode);

        var userOther = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{adminOwn.Id}/share-links",
            ownerCookie,
            new { expiresAt = (DateTimeOffset?)null });
        Assert.Equal(HttpStatusCode.NotFound, userOther.StatusCode);
    }

    [Fact]
    public async Task View_and_edit_collaborators_receive_exact_resource_capabilities()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var collaboratorClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var collaborator = await CreateUserAsync("collaborator");
        var (_, collaboratorCookie, _) = await ApiTestClient.LoginAsync(
            collaboratorClient,
            collaborator.Username,
            collaborator.Password);
        var diagram = await CreateDiagramAsync(
            ownerClient,
            ownerCookie,
            $"协作-{Guid.NewGuid():N}");

        var self = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/collaborators",
            ownerCookie,
            new { userId = GetDemoUserId("user"), permission = "View" });
        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);

        var admin = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/collaborators",
            ownerCookie,
            new { userId = GetDemoUserId("admin"), permission = "View" });
        Assert.Equal(HttpStatusCode.BadRequest, admin.StatusCode);

        var addView = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/collaborators",
            ownerCookie,
            new { username = collaborator.Username, permission = "View" });
        Assert.Equal(HttpStatusCode.Created, addView.StatusCode);

        var duplicate = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/collaborators",
            ownerCookie,
            new { userId = collaborator.Id, permission = "Edit" });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var sharedList = await GetJsonAsync<PagedDiagramResponse>(
            collaboratorClient,
            $"/api/diagrams?scope=shared&search={Uri.EscapeDataString(diagram.Title)}",
            collaboratorCookie);
        var sharedItem = Assert.Single(sharedList.Items);
        Assert.Equal("View", sharedItem.Access);
        var collaboratorSummary = await GetJsonAsync<WorkspaceSummaryResponse>(
            collaboratorClient,
            "/api/diagrams/summary",
            collaboratorCookie);
        Assert.True(collaboratorSummary.SharedCount >= 1);
        var viewDetail = await GetJsonAsync<DiagramDetailResponse>(
            collaboratorClient,
            $"/api/diagrams/{diagram.Id}",
            collaboratorCookie);
        Assert.True(viewDetail.ReadOnly);
        Assert.True(viewDetail.CanCopy);
        Assert.False(viewDetail.CanDelete);
        Assert.True(
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/content",
                    collaboratorCookie))).IsSuccessStatusCode);
        var viewSave = await SaveAsync(
            collaboratorClient,
            collaboratorCookie,
            diagram.Id,
            1,
            "<mxfile>view-write</mxfile>");
        Assert.Equal(HttpStatusCode.Forbidden, viewSave.StatusCode);

        var updateEdit = await SendJsonAsync(
            ownerClient,
            HttpMethod.Patch,
            $"/api/diagrams/{diagram.Id}/collaborators/{collaborator.Id}",
            ownerCookie,
            new { permission = "Edit" });
        Assert.Equal(HttpStatusCode.OK, updateEdit.StatusCode);

        var editDetail = await GetJsonAsync<DiagramDetailResponse>(
            collaboratorClient,
            $"/api/diagrams/{diagram.Id}",
            collaboratorCookie);
        Assert.False(editDetail.ReadOnly);
        Assert.Equal("Edit", editDetail.Access);
        Assert.True(editDetail.CanCopy);
        Assert.False(editDetail.CanRename);
        Assert.False(editDetail.CanShare);

        var editSave = await SaveAsync(
            collaboratorClient,
            collaboratorCookie,
            diagram.Id,
            1,
            "<mxfile>edit-save</mxfile>");
        Assert.Equal(HttpStatusCode.OK, editSave.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/versions",
                    collaboratorCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Post,
                    $"/api/diagrams/{diagram.Id}/versions/1/restore",
                    collaboratorCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Post,
                    $"/api/diagrams/{diagram.Id}/copy",
                    collaboratorCookie))).StatusCode);

        var rename = await SendJsonAsync(
            collaboratorClient,
            HttpMethod.Patch,
            $"/api/diagrams/{diagram.Id}",
            collaboratorCookie,
            new { title = "越权重命名" });
        Assert.Equal(HttpStatusCode.NotFound, rename.StatusCode);
        var delete = await collaboratorClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Delete,
                $"/api/diagrams/{diagram.Id}",
                collaboratorCookie));
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        var share = await SendJsonAsync(
            collaboratorClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/share-links",
            collaboratorCookie,
            new { expiresAt = (DateTimeOffset?)null });
        Assert.Equal(HttpStatusCode.NotFound, share.StatusCode);

        var remove = await ownerClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Delete,
                $"/api/diagrams/{diagram.Id}/collaborators/{collaborator.Id}",
                ownerCookie));
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/content",
                    collaboratorCookie))).StatusCode);
    }

    [Fact]
    public async Task Ownership_transfer_is_atomic_demotes_old_owner_and_moves_to_root()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var newOwnerClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var newOwner = await CreateUserAsync("newowner");
        var (_, newOwnerCookie, _) = await ApiTestClient.LoginAsync(
            newOwnerClient,
            newOwner.Username,
            newOwner.Password);
        var folder = await CreateFolderAsync(ownerClient, ownerCookie, $"转交文件夹-{Guid.NewGuid():N}");
        var diagram = await CreateDiagramAsync(
            ownerClient,
            ownerCookie,
            $"转交-{Guid.NewGuid():N}",
            folder.Id);
        Assert.Equal(
            HttpStatusCode.Created,
            (await SendJsonAsync(
                ownerClient,
                HttpMethod.Post,
                $"/api/diagrams/{diagram.Id}/collaborators",
                ownerCookie,
                new { userId = newOwner.Id, permission = "Edit" })).StatusCode);

        var transfer = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/transfer",
            ownerCookie,
            new { newOwnerUsername = newOwner.Username });
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);
        var transferred = await ApiTestClient.ReadAsync<DiagramDetailResponse>(transfer);
        Assert.Equal(newOwner.Id, transferred.OwnerId);
        Assert.Null(transferred.FolderId);
        Assert.Equal("Edit", transferred.Access);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            var stored = await db.Diagrams.SingleAsync(item => item.Id == diagram.Id);
            Assert.Equal(newOwner.Id, stored.OwnerId);
            Assert.Null(stored.FolderId);
            var collaborators = await db.DiagramCollaborators
                .Where(item => item.DiagramId == diagram.Id)
                .ToListAsync();
            var formerOwner = Assert.Single(collaborators);
            Assert.Equal(GetDemoUserId("user"), formerOwner.UserId);
            Assert.Equal(CollaboratorPermission.Edit, formerOwner.Permission);
        }

        var formerOwnerSave = await SaveAsync(
            ownerClient,
            ownerCookie,
            diagram.Id,
            1,
            "<mxfile>former-owner</mxfile>");
        Assert.Equal(HttpStatusCode.OK, formerOwnerSave.StatusCode);
        var formerOwnerShare = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/share-links",
            ownerCookie,
            new { expiresAt = (DateTimeOffset?)null });
        Assert.Equal(HttpStatusCode.NotFound, formerOwnerShare.StatusCode);

        var newOwnerDetail = await GetJsonAsync<DiagramDetailResponse>(
            newOwnerClient,
            $"/api/diagrams/{diagram.Id}",
            newOwnerCookie);
        Assert.Equal("Owner", newOwnerDetail.Access);
        Assert.Equal(newOwner.Id, newOwnerDetail.OwnerId);

        var transferToAdmin = await SendJsonAsync(
            newOwnerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/transfer",
            newOwnerCookie,
            new { newOwnerId = GetDemoUserId("admin") });
        Assert.Equal(HttpStatusCode.BadRequest, transferToAdmin.StatusCode);
    }

    [Fact]
    public async Task Recycling_a_diagram_immediately_blocks_guest_collaborator_and_version_access()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var collaboratorClient = ApiTestClient.Create(factory);
        using var guestClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var collaborator = await CreateUserAsync("trashcollab");
        var (_, collaboratorCookie, _) = await ApiTestClient.LoginAsync(
            collaboratorClient,
            collaborator.Username,
            collaborator.Password);
        var diagram = await CreateDiagramAsync(
            ownerClient,
            ownerCookie,
            $"回收分享-{Guid.NewGuid():N}");
        var linkResponse = await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/share-links",
            ownerCookie,
            new { expiresAt = (DateTimeOffset?)null });
        var link = await ApiTestClient.ReadAsync<ShareLinkCreatedResponse>(linkResponse);
        await SendJsonAsync(
            ownerClient,
            HttpMethod.Post,
            $"/api/diagrams/{diagram.Id}/collaborators",
            ownerCookie,
            new { userId = collaborator.Id, permission = "Edit" });

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ownerClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Delete,
                    $"/api/diagrams/{diagram.Id}",
                    ownerCookie))).StatusCode);

        var guest = await guestClient.GetAsync(
            $"/api/shared/{Uri.EscapeDataString(link.Token)}");
        Assert.Equal(HttpStatusCode.Gone, guest.StatusCode);
        Assert.True(guest.Headers.CacheControl?.NoStore);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/content",
                    collaboratorCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await collaboratorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/versions",
                    collaboratorCookie))).StatusCode);
    }

    private Guid GetDemoUserId(string username)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<FlowPactDbContext>()
            .Users.Single(user => user.Username == username)
            .Id;
    }

    private async Task<DemoUser> CreateUserAsync(string prefix)
    {
        var username = $"{prefix}-{Guid.NewGuid():N}"[..32];
        const string password = "integration-password";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var now = clock.UtcNow;
            var user = User.Create(
                Guid.CreateVersion7(),
                username,
                $"{prefix} 用户",
                hasher.Hash(password),
                now);
            db.Users.Add(user);
            db.UserRoles.Add(new UserRole(user.Id, "User"));
            await db.SaveChangesAsync();
            return new DemoUser(user.Id, username, password);
        }
    }

    private async Task<DiagramResponse> CreateDiagramAsync(
        HttpClient client,
        string cookie,
        string title,
        Guid? folderId = null)
    {
        var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/diagrams",
            cookie,
            new { title, folderId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ApiTestClient.ReadAsync<DiagramResponse>(response);
    }

    private async Task<FolderResponse> CreateFolderAsync(
        HttpClient client,
        string cookie,
        string name)
    {
        var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/folders",
            cookie,
            new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ApiTestClient.ReadAsync<FolderResponse>(response);
    }

    private static Task<HttpResponseMessage> SaveAsync(
        HttpClient client,
        string cookie,
        Guid diagramId,
        int baseVersionNo,
        string content)
    {
        return SendJsonAsync(
            client,
            HttpMethod.Put,
            $"/api/diagrams/{diagramId}/content",
            cookie,
            new { content, baseVersionNo });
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

    private static async Task AssertProblemCodeAsync(
        HttpResponseMessage response,
        string expectedCode)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedCode, json.RootElement.GetProperty("code").GetString());
    }

    private sealed record DemoUser(Guid Id, string Username, string Password);

    private sealed record ShareLinkCreatedResponse(
        Guid Id,
        string Token,
        DateTimeOffset? ExpiresAt,
        DateTimeOffset CreatedAt);

    private sealed record SharingResponse(IReadOnlyList<ShareLinkStatusResponse> Links);

    private sealed record ShareLinkStatusResponse(
        Guid Id,
        string Status,
        long AccessCount);

    private sealed record SharedDiagramResponse(
        string Title,
        string Content,
        int CurrentVersionNo,
        DateTimeOffset UpdatedAt);

    private sealed record DiagramResponse(
        Guid Id,
        string Title,
        Guid OwnerId,
        string Access);

    private sealed record PagedDiagramResponse(IReadOnlyList<DiagramResponse> Items);

    private sealed record DiagramDetailResponse(
        Guid Id,
        Guid OwnerId,
        Guid? FolderId,
        string Access,
        bool ReadOnly,
        bool CanDelete,
        bool CanRename,
        bool CanCopy,
        bool CanShare);

    private sealed record FolderResponse(Guid Id, string Name);

    private sealed record WorkspaceSummaryResponse(
        int OwnedCount,
        int SharedCount,
        int UpdatedTodayCount);
}
