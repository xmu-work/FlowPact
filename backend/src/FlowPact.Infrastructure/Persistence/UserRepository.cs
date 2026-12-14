using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FlowPact.Infrastructure.Persistence;

public sealed class UserRepository(FlowPactDbContext dbContext) : IUserRepository
{
    public Task<User?> GetByUsernameAsync(
        string username,
        CancellationToken cancellationToken)
    {
        return dbContext.Users
            .SingleOrDefaultAsync(user => user.Username == username, cancellationToken);
    }
}

public sealed class SessionRepository(FlowPactDbContext dbContext) : ISessionRepository
{
    public Task AddAsync(UserSession session, CancellationToken cancellationToken)
    {
        dbContext.UserSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<UserSession?> GetByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        return dbContext.UserSessions
            .SingleOrDefaultAsync(session => session.Id == sessionId, cancellationToken);
    }

    public async Task<AuthenticatedPrincipal?> GetActivePrincipalAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var data = await (
                from session in dbContext.UserSessions.AsNoTracking()
                join user in dbContext.Users.AsNoTracking() on session.UserId equals user.Id
                join userRole in dbContext.UserRoles.AsNoTracking()
                    on user.Id equals userRole.UserId
                where session.TokenHash == tokenHash
                    && session.RevokedAt == null
                    && session.ExpiresAt > now
                    && user.Status == UserStatus.Active
                select new
                {
                    session.Id,
                    session.UserId,
                    user.Username,
                    user.DisplayName,
                    userRole.RoleCode
                })
            .SingleOrDefaultAsync(cancellationToken);
        if (data is null)
        {
            return null;
        }

        var permissions = await dbContext.RolePermissions
            .AsNoTracking()
            .Where(item => item.RoleCode == data.RoleCode)
            .OrderBy(item => item.PermissionCode)
            .Select(item => item.PermissionCode)
            .ToListAsync(cancellationToken);

        return new AuthenticatedPrincipal(
            data.Id,
            data.UserId,
            data.Username,
            data.DisplayName,
            data.RoleCode,
            permissions);
    }
}
