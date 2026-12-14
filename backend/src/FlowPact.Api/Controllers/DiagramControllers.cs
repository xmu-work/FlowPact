using System.Globalization;
using System.Text.Json;
using FlowPact.Api.Security;
using FlowPact.Application.Common;
using FlowPact.Application.Diagrams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowPact.Api.Controllers;

[ApiController]
[Route("api/diagrams")]
[Authorize]
public sealed class DiagramController(
    DiagramService diagrams,
    DiagramLifecycleService lifecycle) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DiagramListPage>> List(
        [FromQuery] string? scope,
        [FromQuery] string? search,
        [FromQuery] string? folderId,
        [FromQuery] string? createdFrom,
        [FromQuery] string? createdTo,
        [FromQuery] string? sort,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListDiagramsQuery(
            scope ?? "all",
            search,
            folderId,
            ParseDate(createdFrom, "createdFrom"),
            ParseDate(createdTo, "createdTo"),
            sort ?? "updated_desc",
            page ?? 1,
            pageSize ?? 20);
        var result = await diagrams.ListAsync(
            User.GetAuthenticatedSession(),
            query,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("summary")]
    public async Task<ActionResult<WorkspaceSummaryView>> Summary(CancellationToken cancellationToken)
    {
        return Ok(await diagrams.GetSummaryAsync(
            User.GetAuthenticatedSession(),
            cancellationToken));
    }

    [HttpPost]
    [Authorize(Policy = "Permission:diagram.create")]
    public async Task<ActionResult<DiagramDetailView>> Create(
        CreateDiagramRequest request,
        CancellationToken cancellationToken)
    {
        var result = await diagrams.CreateAsync(
            User.GetAuthenticatedSession(),
            new CreateDiagramCommand(request.Title ?? string.Empty, request.FolderId),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = "Permission:diagram.edit_own")]
    public async Task<ActionResult<DiagramDetailView>> Update(
        Guid id,
        UpdateDiagramRequest request,
        CancellationToken cancellationToken)
    {
        var titleChanged = request.Title.ValueKind != JsonValueKind.Undefined;
        var folderChanged = request.FolderId.ValueKind != JsonValueKind.Undefined;
        var title = titleChanged && request.Title.ValueKind == JsonValueKind.String
            ? request.Title.GetString()
            : null;
        Guid? folderId = null;
        if (folderChanged && request.FolderId.ValueKind != JsonValueKind.Null)
        {
            if (request.FolderId.ValueKind != JsonValueKind.String
                || !Guid.TryParse(request.FolderId.GetString(), out var parsedFolderId))
            {
                throw new ValidationFailedException("folderId 参数无效。");
            }

            folderId = parsedFolderId;
        }

        return Ok(await lifecycle.UpdateAsync(
            User.GetAuthenticatedSession(),
            id,
            new UpdateDiagramCommand(titleChanged, title, folderChanged, folderId),
            cancellationToken));
    }

    [HttpPost("{id:guid}/copy")]
    public async Task<ActionResult<DiagramDetailView>> Copy(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await lifecycle.CopyAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "Permission:diagram.delete_own")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        await lifecycle.DeleteAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DiagramDetailView>> Get(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await diagrams.GetAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken));
    }

    [HttpGet("{id:guid}/content")]
    public async Task<ActionResult<DiagramContentView>> GetContent(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await diagrams.GetContentAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken));
    }

    [HttpPut("{id:guid}/content")]
    [Authorize(Policy = PermissionPolicies.DiagramEdit)]
    public async Task<ActionResult<DiagramContentView>> SaveContent(
        Guid id,
        SaveDiagramContentRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Content is null)
        {
            return BadRequest(ApiValidation.Required("content", "请求必须包含图内容。"));
        }

        var result = await diagrams.SaveContentAsync(
            User.GetAuthenticatedSession(),
            new SaveDiagramContentCommand(id, request.Content, request.BaseVersionNo),
            cancellationToken);
        return Ok(result);
    }

    private static DateOnly? ParseDate(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return parsed;
        }

        throw new ValidationFailedException($"{fieldName} 日期格式无效。");
    }

    public sealed record CreateDiagramRequest(string? Title, Guid? FolderId);

    public sealed record UpdateDiagramRequest(JsonElement Title, JsonElement FolderId);

    public sealed record SaveDiagramContentRequest(string? Content, int BaseVersionNo);
}

[ApiController]
[Route("api/folders")]
[Authorize]
public sealed class FolderController(FolderService folders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FolderView>>> List(
        CancellationToken cancellationToken)
    {
        return Ok(await folders.ListAsync(
            User.GetAuthenticatedSession(),
            cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<FolderView>> Create(
        FolderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await folders.CreateAsync(
            User.GetAuthenticatedSession(),
            request.Name,
            cancellationToken);
        return Created($"/api/folders/{result.Id}", result);
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<FolderView>> Update(
        Guid id,
        FolderRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await folders.UpdateAsync(
            User.GetAuthenticatedSession(),
            id,
            request.Name,
            cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        await folders.DeleteAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken);
        return NoContent();
    }

    public sealed record FolderRequest(string? Name);
}

internal static class ApiValidation
{
    public static ValidationProblemDetails Required(string field, string message)
    {
        var problem = new ValidationProblemDetails(
            new Dictionary<string, string[]> { [field] = [message] });
        problem.Extensions["code"] = "VALIDATION_FAILED";
        return problem;
    }
}
