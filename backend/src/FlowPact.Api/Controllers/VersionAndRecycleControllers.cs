using FlowPact.Api.Security;
using FlowPact.Application.Abstractions;
using FlowPact.Application.Diagrams;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowPact.Api.Controllers;

[ApiController]
[Route("api/diagrams/{diagramId:guid}/versions")]
[Authorize]
public sealed class DiagramVersionController(DiagramVersionService versions) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DiagramVersionView>>> List(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return Ok(await versions.ListAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            cancellationToken));
    }

    [HttpGet("{versionNo:int}/preview")]
    public async Task<ActionResult<DiagramVersionPreviewView>> Preview(
        Guid diagramId,
        int versionNo,
        CancellationToken cancellationToken)
    {
        return Ok(await versions.PreviewAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            versionNo,
            cancellationToken));
    }

    [HttpPost("{versionNo:int}/restore")]
    [Authorize(Policy = PermissionPolicies.DiagramEdit)]
    public async Task<ActionResult<DiagramContentView>> Restore(
        Guid diagramId,
        int versionNo,
        CancellationToken cancellationToken)
    {
        return Ok(await versions.RestoreAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            versionNo,
            cancellationToken));
    }
}

[ApiController]
[Route("api/recycle-bin")]
[Authorize]
public sealed class RecycleBinController(DiagramLifecycleService lifecycle) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DiagramListItem>>> List(
        CancellationToken cancellationToken)
    {
        return Ok(await lifecycle.ListRecycleBinAsync(
            User.GetAuthenticatedSession(),
            cancellationToken));
    }

    [HttpPost("{id:guid}/restore")]
    [Authorize(Policy = "Permission:diagram.restore")]
    public async Task<ActionResult<DiagramDetailView>> Restore(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await lifecycle.RestoreAsync(
            User.GetAuthenticatedSession(),
            id,
            cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "Permission:diagram.delete_own")]
    public async Task<IActionResult> Purge(
        Guid id,
        PurgeDiagramRequest request,
        CancellationToken cancellationToken)
    {
        await lifecycle.PurgeAsync(
            User.GetAuthenticatedSession(),
            id,
            request.Confirmation,
            cancellationToken);
        return NoContent();
    }

    public sealed record PurgeDiagramRequest(string? Confirmation);
}
