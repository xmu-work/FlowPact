using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Common;

namespace FlowPact.Application.Diagrams;

internal static class DiagramAccessGuard
{
    public static async Task<DiagramAccessInfo> RequireReadAsync(
        IDiagramRepository diagrams,
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var access = await diagrams.GetActiveAccessAsync(
            diagramId,
            user.UserId,
            cancellationToken);
        if (access is null
            || (user.Role == "Admin" && access.Access != "Owner"))
        {
            throw new ResourceNotFoundException("图");
        }

        return access;
    }

    public static async Task<DiagramAccessInfo> RequireEditAsync(
        IDiagramRepository diagrams,
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var access = await RequireReadAsync(
            diagrams,
            user,
            diagramId,
            cancellationToken);
        if (access.Access == "View")
        {
            throw new PermissionDeniedException();
        }

        return access;
    }

    public static async Task<DiagramAccessInfo> RequireOwnerAsync(
        IDiagramRepository diagrams,
        AuthenticatedSession user,
        Guid diagramId,
        CancellationToken cancellationToken)
    {
        var access = await RequireReadAsync(
            diagrams,
            user,
            diagramId,
            cancellationToken);
        if (access.Access != "Owner")
        {
            throw new ResourceNotFoundException("图");
        }

        return access;
    }
}
