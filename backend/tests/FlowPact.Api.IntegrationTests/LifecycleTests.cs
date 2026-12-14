using System.Net;
using FlowPact.Application.Diagrams;
using FlowPact.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Api.IntegrationTests;

[Collection(MySqlApiCollection.Name)]
public sealed class LifecycleTests(MySqlApiFactory factory)
{
    [Fact]
    public async Task Folder_crud_is_owner_scoped_and_deleting_a_folder_moves_diagrams_to_root_without_a_new_version()
    {
        using var client = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(adminClient, "admin", "admin123");
        var folder = await CreateFolderAsync(client, cookie, $"文件夹-{Guid.NewGuid():N}");
        var diagram = await CreateDiagramAsync(client, cookie, "位于文件夹中的图", folder.Id);

        var duplicate = await SendJsonAsync(
            client,
            HttpMethod.Post,
            "/api/folders",
            cookie,
            new { name = folder.Name });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var crossOwnerDelete = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Delete,
                $"/api/folders/{folder.Id}",
                adminCookie));
        Assert.Equal(HttpStatusCode.NotFound, crossOwnerDelete.StatusCode);

        var renamed = await SendJsonAsync(
            client,
            HttpMethod.Patch,
            $"/api/folders/{folder.Id}",
            cookie,
            new { name = $"{folder.Name}-改名" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal($"{folder.Name}-改名", (await ApiTestClient.ReadAsync<FolderResponse>(renamed)).Name);

        var filtered = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams?folderId={folder.Id}",
                cookie));
        var page = await ApiTestClient.ReadAsync<PagedDiagramResponse>(filtered);
        Assert.Contains(page.Items, item => item.Id == diagram.Id);

        var adminSearch = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams?search={Uri.EscapeDataString(diagram.Title)}",
                adminCookie));
        var adminPage = await ApiTestClient.ReadAsync<PagedDiagramResponse>(adminSearch);
        Assert.DoesNotContain(adminPage.Items, item => item.Id == diagram.Id);

        var delete = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Delete,
                $"/api/folders/{folder.Id}",
                cookie));
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var detail = await GetJsonAsync<DiagramResponse>(
            client,
            $"/api/diagrams/{diagram.Id}",
            cookie);
        Assert.Null(detail.FolderId);
        Assert.Equal(1, detail.CurrentVersionNo);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        Assert.Equal(
            1,
            await db.DiagramVersions.CountAsync(version => version.DiagramId == diagram.Id));
    }

    [Fact]
    public async Task Owner_can_rename_move_and_copy_a_diagram_while_other_users_cannot()
    {
        using var client = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(adminClient, "admin", "admin123");
        var sourceTitle = $"复制源图-{Guid.NewGuid():N}";
        var source = await CreateDiagramAsync(client, cookie, sourceTitle, null);
        const string content = "<mxfile>copy-source</mxfile>";
        Assert.Equal(
            HttpStatusCode.OK,
            (await SaveAsync(client, cookie, source.Id, 1, content)).StatusCode);

        var folder = await CreateFolderAsync(client, cookie, $"移动目标-{Guid.NewGuid():N}");
        var updated = await SendJsonAsync(
            client,
            HttpMethod.Patch,
            $"/api/diagrams/{source.Id}",
            cookie,
            new { title = sourceTitle, folderId = folder.Id });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedDiagram = await ApiTestClient.ReadAsync<DiagramResponse>(updated);
        Assert.Equal(sourceTitle, updatedDiagram.Title);
        Assert.Equal(folder.Id, updatedDiagram.FolderId);
        Assert.Equal(2, updatedDiagram.CurrentVersionNo);

        var adminUpdate = await SendJsonAsync(
            adminClient,
            HttpMethod.Patch,
            $"/api/diagrams/{source.Id}",
            adminCookie,
            new { title = "越权" });
        Assert.Equal(HttpStatusCode.NotFound, adminUpdate.StatusCode);

        var copyResponse = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                $"/api/diagrams/{source.Id}/copy",
                cookie));
        Assert.Equal(HttpStatusCode.Created, copyResponse.StatusCode);
        var copy = await ApiTestClient.ReadAsync<DiagramResponse>(copyResponse);
        Assert.NotEqual(source.Id, copy.Id);
        Assert.Equal($"{sourceTitle} - 副本", copy.Title);
        Assert.Null(copy.FolderId);
        Assert.Equal(1, copy.CurrentVersionNo);
        Assert.Equal(content, (await GetContentAsync(client, cookie, copy.Id)).Content);
        Assert.Equal(content, (await GetContentAsync(client, cookie, source.Id)).Content);

        var moveToRoot = await SendJsonAsync(
            client,
            HttpMethod.Patch,
            $"/api/diagrams/{source.Id}",
            cookie,
            new { folderId = (Guid?)null });
        Assert.Equal(HttpStatusCode.OK, moveToRoot.StatusCode);
        Assert.Null((await ApiTestClient.ReadAsync<DiagramResponse>(moveToRoot)).FolderId);
    }

    [Fact]
    public async Task Delete_restore_and_permanent_delete_enforce_owner_matrix_and_physical_cleanup()
    {
        using var client = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(adminClient, "admin", "admin123");
        var diagram = await CreateDiagramAsync(client, cookie, $"回收站-{Guid.NewGuid():N}", null);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Delete,
                    $"/api/diagrams/{diagram.Id}",
                    cookie))).StatusCode);

        var inaccessibleContent = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/content",
                cookie));
        Assert.Equal(HttpStatusCode.NotFound, inaccessibleContent.StatusCode);

        var recycle = await GetJsonAsync<List<DiagramResponse>>(
            client,
            "/api/recycle-bin",
            cookie);
        var recycled = Assert.Single(recycle, item => item.Id == diagram.Id);
        Assert.Equal("RecycleBin", recycled.Status);
        Assert.NotNull(recycled.DeletedAt);
        Assert.NotNull(recycled.PurgeAt);
        Assert.InRange(
            (recycled.PurgeAt!.Value - recycled.DeletedAt!.Value).TotalDays,
            29.99,
            30.01);

        var restored = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                $"/api/recycle-bin/{diagram.Id}/restore",
                cookie));
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal("Active", (await ApiTestClient.ReadAsync<DiagramResponse>(restored)).Status);

        var adminOwn = await CreateDiagramAsync(adminClient, adminCookie, "Admin 自己的图", null);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await adminClient.SendAsync(
                ApiTestClient.Request(
                    HttpMethod.Delete,
                    $"/api/diagrams/{adminOwn.Id}",
                    adminCookie))).StatusCode);
        var adminRestore = await adminClient.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                $"/api/recycle-bin/{adminOwn.Id}/restore",
                adminCookie));
        Assert.Equal(HttpStatusCode.Forbidden, adminRestore.StatusCode);

        await DeleteAsync(client, cookie, diagram.Id);
        var wrongConfirmation = await SendJsonAsync(
            client,
            HttpMethod.Delete,
            $"/api/recycle-bin/{diagram.Id}",
            cookie,
            new { confirmation = "错误标题" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongConfirmation.StatusCode);
        var stillInRecycle = await GetJsonAsync<List<DiagramResponse>>(
            client,
            "/api/recycle-bin",
            cookie);
        Assert.Contains(stillInRecycle, item => item.Id == diagram.Id);

        var confirmation = await SendJsonAsync(
            client,
            HttpMethod.Delete,
            $"/api/recycle-bin/{diagram.Id}",
            cookie,
            new { confirmation = diagram.Title });
        Assert.Equal(HttpStatusCode.NoContent, confirmation.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        Assert.False(await db.Diagrams.AnyAsync(item => item.Id == diagram.Id));
        Assert.False(await db.DiagramContents.AnyAsync(item => item.DiagramId == diagram.Id));
        Assert.False(await db.DiagramVersions.AnyAsync(item => item.DiagramId == diagram.Id));
    }

    [Fact]
    public async Task Expired_cleanup_physically_deletes_only_due_recycle_bin_diagrams()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var due = await CreateDiagramAsync(client, cookie, $"到期-{Guid.NewGuid():N}", null);
        var retained = await CreateDiagramAsync(client, cookie, $"未到期-{Guid.NewGuid():N}", null);
        await DeleteAsync(client, cookie, due.Id);
        await DeleteAsync(client, cookie, retained.Id);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            await db.Diagrams
                .Where(item => item.Id == due.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        item => item.PurgeAt,
                        DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var maintenance = scope.ServiceProvider.GetRequiredService<DiagramMaintenanceService>();
            await maintenance.PurgeExpiredAsync(cancellationToken: default);
        }

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        Assert.False(await verifyDb.Diagrams.AnyAsync(item => item.Id == due.Id));
        Assert.True(await verifyDb.Diagrams.AnyAsync(item => item.Id == retained.Id));
    }

    [Fact]
    public async Task Version_list_preview_and_restore_preserve_target_snapshot_and_create_a_new_version()
    {
        using var client = ApiTestClient.Create(factory);
        using var adminClient = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var (_, adminCookie, _) = await ApiTestClient.LoginAsync(adminClient, "admin", "admin123");
        var diagram = await CreateDiagramAsync(client, cookie, $"版本-{Guid.NewGuid():N}", null);
        const string version2Xml = "  <mxfile>version-2 &amp;\n</mxfile>  ";
        const string version3Xml = "<mxfile>version-3</mxfile>";
        Assert.Equal(
            HttpStatusCode.OK,
            (await SaveAsync(client, cookie, diagram.Id, 1, version2Xml)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await SaveAsync(client, cookie, diagram.Id, 2, version3Xml)).StatusCode);

        var listResponse = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/versions",
                cookie));
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listJson = await listResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"content\"", listJson, StringComparison.OrdinalIgnoreCase);
        var versions = await ApiTestClient.ReadAsync<List<VersionResponse>>(listResponse);
        Assert.Equal([3, 2, 1], versions.Select(version => version.VersionNo));
        Assert.True(versions[0].IsCurrent);

        var preview = await GetJsonAsync<VersionPreviewResponse>(
            client,
            $"/api/diagrams/{diagram.Id}/versions/2/preview",
            cookie);
        Assert.Equal(version2Xml, preview.Content);
        Assert.Equal(2, preview.VersionNo);

        var adminPreview = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Get,
                $"/api/diagrams/{diagram.Id}/versions/2/preview",
                adminCookie));
        Assert.Equal(HttpStatusCode.NotFound, adminPreview.StatusCode);

        var restore = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                $"/api/diagrams/{diagram.Id}/versions/2/restore",
                cookie));
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        var restored = await ApiTestClient.ReadAsync<ContentResponse>(restore);
        Assert.Equal(4, restored.CurrentVersionNo);
        Assert.Equal(version2Xml, restored.Content);
        Assert.Equal(version2Xml, (await GetContentAsync(client, cookie, diagram.Id)).Content);

        var afterRestore = await GetJsonAsync<List<VersionResponse>>(
            client,
            $"/api/diagrams/{diagram.Id}/versions",
            cookie);
        Assert.Equal(4, afterRestore[0].VersionNo);
        Assert.Equal(2, afterRestore[0].SourceVersionNo);
        var targetPreviewAfterRestore = await GetJsonAsync<VersionPreviewResponse>(
            client,
            $"/api/diagrams/{diagram.Id}/versions/2/preview",
            cookie);
        Assert.Equal(version2Xml, targetPreviewAfterRestore.Content);

        var nextSave = await SaveAsync(client, cookie, diagram.Id, 4, "<mxfile>version-5</mxfile>");
        Assert.Equal(HttpStatusCode.OK, nextSave.StatusCode);
    }

    [Fact]
    public async Task Rollback_continues_to_enforce_the_latest_20_version_limit()
    {
        using var client = ApiTestClient.Create(factory);
        var (_, cookie, _) = await ApiTestClient.LoginAsync(client, "user", "user123");
        var diagram = await CreateDiagramAsync(client, cookie, $"回滚保留-{Guid.NewGuid():N}", null);

        for (var version = 1; version <= 19; version++)
        {
            Assert.Equal(
                HttpStatusCode.OK,
                (await SaveAsync(
                    client,
                    cookie,
                    diagram.Id,
                    version,
                    $"<mxfile>retention-{version + 1}</mxfile>")).StatusCode);
        }

        var rollback = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Post,
                $"/api/diagrams/{diagram.Id}/versions/19/restore",
                cookie));
        Assert.Equal(HttpStatusCode.OK, rollback.StatusCode);
        var current = await ApiTestClient.ReadAsync<ContentResponse>(rollback);
        Assert.Equal(21, current.CurrentVersionNo);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        var retained = await db.DiagramVersions
            .Where(version => version.DiagramId == diagram.Id)
            .OrderBy(version => version.VersionNo)
            .Select(version => version.VersionNo)
            .ToListAsync();
        Assert.Equal(Enumerable.Range(2, 20), retained);
        Assert.Contains(19, retained);
    }

    private static async Task<FolderResponse> CreateFolderAsync(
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

    private static async Task<DiagramResponse> CreateDiagramAsync(
        HttpClient client,
        string cookie,
        string title,
        Guid? folderId)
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

    private static async Task<ContentResponse> GetContentAsync(
        HttpClient client,
        string cookie,
        Guid diagramId)
    {
        return await GetJsonAsync<ContentResponse>(
            client,
            $"/api/diagrams/{diagramId}/content",
            cookie);
    }

    private static async Task DeleteAsync(HttpClient client, string cookie, Guid diagramId)
    {
        var response = await client.SendAsync(
            ApiTestClient.Request(
                HttpMethod.Delete,
                $"/api/diagrams/{diagramId}",
                cookie));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private sealed record FolderResponse(
        Guid Id,
        string Name,
        int DiagramCount);

    private sealed record DiagramResponse(
        Guid Id,
        string Title,
        string OwnerId,
        Guid? FolderId,
        string Access,
        string Status,
        int CurrentVersionNo,
        DateTimeOffset? DeletedAt,
        DateTimeOffset? PurgeAt);

    private sealed record PagedDiagramResponse(
        IReadOnlyList<DiagramResponse> Items,
        int Page,
        int PageSize,
        int Total);

    private sealed record ContentResponse(
        Guid DiagramId,
        string Content,
        int CurrentVersionNo,
        DateTimeOffset UpdatedAt);

    private sealed record VersionResponse(
        int VersionNo,
        int SizeBytes,
        string CreatedBy,
        string CreatedByName,
        DateTimeOffset CreatedAt,
        int? SourceVersionNo,
        bool IsCurrent);

    private sealed record VersionPreviewResponse(
        Guid DiagramId,
        int VersionNo,
        string Content,
        int SizeBytes,
        DateTimeOffset CreatedAt);
}
