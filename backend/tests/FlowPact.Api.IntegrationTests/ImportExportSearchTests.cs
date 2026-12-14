using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using FlowPact.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Api.IntegrationTests;

[Collection(MySqlApiCollection.Name)]
public sealed class ImportExportSearchTests(MySqlApiFactory factory)
{
    [Fact]
    public async Task Import_preserves_raw_content_creates_version_one_and_enforces_size_and_extension()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var folder = await ApiTestClient.ReadAsync<FolderResponse>(
            await SendJsonAsync(
                client,
                HttpMethod.Post,
                "/api/folders",
                cookie,
                new { name = $"导入文件夹-{Guid.NewGuid():N}" }));
        const string content =
            "  <mxfile host=\"FlowPact\">\r\n<diagram id=\"imported &amp;\">原文</diagram>\n</mxfile>  ";

        var import = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/diagrams/import",
            cookie,
            new { fileName = "payments.drawio", content, folderId = folder.Id });
        Assert.Equal(HttpStatusCode.Created, import.StatusCode);
        var created = await ApiTestClient.ReadAsync<DiagramResponse>(import);
        Assert.Equal("payments", created.Title);
        Assert.Equal(folder.Id, created.FolderId);
        Assert.Equal(1, created.CurrentVersionNo);

        var current = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{created.Id}/content",
                cookie));
        Assert.Equal(content, (await ApiTestClient.ReadAsync<ContentResponse>(current)).Content);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            var version = await db.DiagramVersions.SingleAsync(
                item => item.DiagramId == created.Id);
            Assert.Equal(1, version.VersionNo);
            Assert.Equal(content, version.Xml);
        }

        var wrongExtension = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/diagrams/import",
            cookie,
            new { fileName = "payments.xml", content, folderId = (Guid?)null });
        Assert.Equal(HttpStatusCode.BadRequest, wrongExtension.StatusCode);

        var tooLarge = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/diagrams/import",
            cookie,
            new
            {
                fileName = "large.drawio",
                content = new string('x', 5 * 1024 * 1024 + 1),
                folderId = (Guid?)null
            });
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
    }

    [Fact]
    public async Task Drawio_export_returns_raw_content_and_only_owner_or_editor_may_download()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var editorClient = ApiTestClient.Create(factory);
        using var viewerClient = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        using var anonymousClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var editor = await CreateUserAsync("export-editor");
        var viewer = await CreateUserAsync("export-viewer");
        var (_, editorCookie, _) = await ApiTestClient.LoginAsync(
            editorClient,
            editor.Username,
            editor.Password);
        var (_, viewerCookie, _) = await ApiTestClient.LoginAsync(
            viewerClient,
            viewer.Username,
            viewer.Password);
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(
            adminClient,
            "admin",
            "admin123");
        var diagram = await CreateDiagramAsync(ownerClient, ownerCookie, "导出权限测试");
        const string xml = "<mxfile>raw-export-&amp;</mxfile>";
        Assert.Equal(
            HttpStatusCode.OK,
            (await SendJsonAsync(
                ownerClient,
                HttpMethod.Put,
                $"/api/diagrams/{diagram.Id}/content",
                ownerCookie,
                new { content = xml, baseVersionNo = 1 })).StatusCode);
        await AddCollaboratorAsync(ownerClient, ownerCookie, diagram.Id, editor.Id, "Edit");
        await AddCollaboratorAsync(ownerClient, ownerCookie, diagram.Id, viewer.Id, "View");

        var ownerExport = await ownerClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/export/drawio",
                ownerCookie));
        Assert.Equal(HttpStatusCode.OK, ownerExport.StatusCode);
        Assert.Equal("application/vnd.jgraph.mxfile", ownerExport.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", ownerExport.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(xml, Encoding.UTF8.GetString(await ownerExport.Content.ReadAsByteArrayAsync()));

        Assert.Equal(
            HttpStatusCode.OK,
            (await editorClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/export/drawio",
                    editorCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await viewerClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/export/drawio",
                    viewerCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await adminClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Get,
                    $"/api/diagrams/{diagram.Id}/export/drawio",
                    adminCookie))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymousClient.GetAsync(
                $"/api/diagrams/{diagram.Id}/export/drawio")).StatusCode);
    }

    [Fact]
    public async Task Dedicated_search_endpoint_returns_only_accessible_metadata()
    {
        using var ownerClient = ApiTestClient.Create(factory);
        using var collaboratorClient = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, ownerCookie, _) = await ApiTestClient.LoginAsync(ownerClient, "user", "user123");
        var collaborator = await CreateUserAsync("search-user");
        var (_, collaboratorCookie, _) = await ApiTestClient.LoginAsync(
            collaboratorClient,
            collaborator.Username,
            collaborator.Password);
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(
            adminClient,
            "admin",
            "admin123");
        var marker = $"search-{Guid.NewGuid():N}";
        var diagram = await CreateDiagramAsync(ownerClient, ownerCookie, marker);
        await AddCollaboratorAsync(
            ownerClient,
            ownerCookie,
            diagram.Id,
            collaborator.Id,
            "View");

        var collaboratorSearch = await collaboratorClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/search/diagrams?search={Uri.EscapeDataString(marker)}&scope=shared",
                collaboratorCookie));
        Assert.Equal(HttpStatusCode.OK, collaboratorSearch.StatusCode);
        var body = await collaboratorSearch.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"content\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"xml\"", body, StringComparison.OrdinalIgnoreCase);
        var page = await ApiTestClient.ReadAsync<PagedResponse>(collaboratorSearch);
        var item = Assert.Single(page.Items);
        Assert.Equal(diagram.Id, item.Id);
        Assert.Equal("View", item.Access);

        var adminSearch = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/search/diagrams?search={Uri.EscapeDataString(marker)}",
                adminCookie));
        var adminPage = await ApiTestClient.ReadAsync<PagedResponse>(adminSearch);
        Assert.DoesNotContain(adminPage.Items, result => result.Id == diagram.Id);
    }

    private async Task<ManagedUser> CreateUserAsync(string prefix)
    {
        var username = $"{prefix}-{Guid.NewGuid():N}"[..30];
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
                "导入导出测试用户",
                hasher.Hash(password),
                now);
            db.Users.Add(user);
            db.UserRoles.Add(new UserRole(user.Id, "User"));
            await db.SaveChangesAsync();
            return new ManagedUser(user.Id, username, password);
        }
    }

    private static async Task<DiagramResponse> CreateDiagramAsync(
        HttpClient client,
        string cookie,
        string title)
    {
        var response = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/diagrams",
            cookie,
            new { title, folderId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ApiTestClient.ReadAsync<DiagramResponse>(response);
    }

    private static Task AddCollaboratorAsync(
        HttpClient client,
        string cookie,
        Guid diagramId,
        Guid userId,
        string permission)
    {
        return SendJsonAsync(
            client,
            HttpMethod.Post,
            $"/api/diagrams/{diagramId}/collaborators",
            cookie,
            new { userId, permission });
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

    private sealed record ManagedUser(Guid Id, string Username, string Password);

    private sealed record FolderResponse(Guid Id);

    private sealed record DiagramResponse(
        Guid Id,
        string Title,
        Guid? FolderId,
        int CurrentVersionNo,
        string Access);

    private sealed record ContentResponse(string Content);

    private sealed record PagedResponse(IReadOnlyList<DiagramResponse> Items);
}
