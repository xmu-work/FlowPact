using System.Globalization;
using System.Text;
using FlowPact.Api.Security;
using FlowPact.Application.Common;
using FlowPact.Application.Diagrams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowPact.Api.Controllers;

[ApiController]
[Route("api/diagrams")]
[Authorize]
public sealed class DiagramTransferController(DiagramService diagrams) : ControllerBase
{
    [HttpPost("import")]
    [Authorize(Policy = "Permission:diagram.create")]
    public async Task<ActionResult<DiagramDetailView>> Import(
        ImportDiagramRequest request,
        CancellationToken cancellationToken)
    {
        var result = await diagrams.ImportAsync(
            User.GetAuthenticatedSession(),
            request.FileName,
            request.Content,
            request.FolderId,
            cancellationToken);
        return Created($"/api/diagrams/{result.Id}", result);
    }

    [HttpGet("{id:guid}/export/drawio")]
    [Authorize(Policy = PermissionPolicies.DiagramEdit)]
    public async Task<IActionResult> ExportDrawio(
        Guid id,
        CancellationToken cancellationToken)
    {
        var exported = await diagrams.ExportRawAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(
            Encoding.UTF8.GetBytes(exported.Content),
            "application/vnd.jgraph.mxfile",
            exported.FileName);
    }

    public sealed record ImportDiagramRequest(
        string? FileName,
        string? Content,
        Guid? FolderId);
}

[ApiController]
[Route("api/search")]
[Authorize]
public sealed class DiagramSearchController(DiagramService diagrams) : ControllerBase
{
    [HttpGet("diagrams")]
    public async Task<ActionResult<DiagramListPage>> Search(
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
        return Ok(await diagrams.ListAsync(
            User.GetAuthenticatedSession(),
            new ListDiagramsQuery(
                scope ?? "all",
                search,
                folderId,
                ParseDate(createdFrom, "createdFrom"),
                ParseDate(createdTo, "createdTo"),
                sort ?? "updated_desc",
                page ?? 1,
                pageSize ?? 20),
            cancellationToken));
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
}
