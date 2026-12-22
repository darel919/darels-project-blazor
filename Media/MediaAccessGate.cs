using System.Security.Claims;
using dpOnDotnet.Auth;
using dpOnDotnet.Projects;
using Microsoft.AspNetCore.Authorization;

namespace dpOnDotnet.Media;

internal enum MediaAccess { Public, AuthorOnly }

internal sealed class MediaAccessGate(IProjectStore projects, IAuthorizationService authorization)
{
    public async Task<MediaAccess?> GrantAsync(ClaimsPrincipal user, string projectId, CancellationToken ct)
    {
        if (await projects.IsPubliclyVisibleAsync(projectId, ct))
        {
            return MediaAccess.Public;
        }

        var decision = await authorization.AuthorizeAsync(user, Policies.Author);
        if (!decision.Succeeded)
        {
            return null;
        }

        var project = await projects.FindAsync(projectId, ct);
        return project is { ArchivedAt: null } ? MediaAccess.AuthorOnly : null;
    }
}
