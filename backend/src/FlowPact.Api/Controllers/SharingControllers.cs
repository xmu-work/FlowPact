using FlowPact.Api.Security;
using FlowPact.Application.Diagrams;
using FlowPact.Application.Sharing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowPact.Api.Controllers;

[ApiController]
[Route("api/diagrams/{diagramId:guid}")]
[Authorize]
public sealed class DiagramSharingController(SharingService sharing) : ControllerBase
{
    [HttpPost("share-links")]
    [Authorize(Policy = "Permission:diagram.share")]
    public async Task<ActionResult<ShareLinkCreatedView>> CreateShareLink(
        Guid diagramId,
        CreateShareLinkRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sharing.CreateShareLinkAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            request.ExpiresAt,
            cancellationToken);
        return Created(
            $"/api/diagrams/{diagramId}/sharing",
            result);
    }

    [HttpDelete("share-links/{linkId:guid}")]
    [Authorize(Policy = "Permission:diagram.share")]
    public async Task<IActionResult> RevokeShareLink(
        Guid diagramId,
        Guid linkId,
        CancellationToken cancellationToken)
    {
        await sharing.RevokeShareLinkAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            linkId,
            cancellationToken);
        return NoContent();
    }

    [HttpGet("sharing")]
    [Authorize(Policy = "Permission:diagram.share")]
    public async Task<ActionResult<DiagramSharingView>> GetSharing(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return Ok(await sharing.GetSharingAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            cancellationToken));
    }

    [HttpGet("collaborators")]
    public async Task<ActionResult<IReadOnlyList<CollaboratorView>>> ListCollaborators(
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        return Ok(await sharing.ListCollaboratorsAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            cancellationToken));
    }

    [HttpPost("collaborators")]
    public async Task<ActionResult<CollaboratorView>> AddCollaborator(
        Guid diagramId,
        CollaboratorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sharing.AddCollaboratorAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            request.UserId,
            request.Username,
            request.Permission,
            cancellationToken);
        return Created(
            $"/api/diagrams/{diagramId}/collaborators/{result.UserId}",
            result);
    }

    [HttpPatch("collaborators/{userId:guid}")]
    public async Task<ActionResult<CollaboratorView>> UpdateCollaborator(
        Guid diagramId,
        Guid userId,
        CollaboratorRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await sharing.UpdateCollaboratorAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            userId,
            request.Permission,
            cancellationToken));
    }

    [HttpDelete("collaborators/{userId:guid}")]
    public async Task<IActionResult> RemoveCollaborator(
        Guid diagramId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await sharing.RemoveCollaboratorAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            userId,
            cancellationToken);
        return NoContent();
    }

    [HttpPost("transfer")]
    [Authorize(Policy = "Permission:diagram.transfer")]
    public async Task<ActionResult<DiagramDetailView>> Transfer(
        Guid diagramId,
        TransferOwnershipRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await sharing.TransferOwnershipAsync(
            User.GetAuthenticatedSession(),
            diagramId,
            request.NewOwnerId,
            request.NewOwnerUsername,
            cancellationToken));
    }

    public sealed record CreateShareLinkRequest(DateTimeOffset? ExpiresAt);

    public sealed record CollaboratorRequest(
        Guid? UserId,
        string? Username,
        string? Permission);

    public sealed record TransferOwnershipRequest(
        Guid? NewOwnerId,
        string? NewOwnerUsername);
}

[ApiController]
[Route("api/shared")]
[AllowAnonymous]
public sealed class SharedAccessController(SharingService sharing) : ControllerBase
{
    [HttpGet("{token}")]
    [AllowAnonymous]
    public async Task<ActionResult<SharedDiagramView>> Get(
        string token,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return Ok(await sharing.GetSharedDiagramAsync(token, cancellationToken));
    }
}
