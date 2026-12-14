using FlowPact.Application.Abstractions;
using FlowPact.Application.Common;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Authentication;

public sealed class AuthenticationService(
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    ISecretTokenService tokens,
    IClock clock,
    IUnitOfWork unitOfWork,
    AuthenticationSettings settings)
{
    public async Task<LoginResult> LoginAsync(
        LoginCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Username) || string.IsNullOrEmpty(command.Password))
        {
            throw new ValidationFailedException("请输入账号和密码。");
        }

        var normalizedUsername = command.Username.Trim().ToLowerInvariant();
        var user = await users.GetByUsernameAsync(normalizedUsername, cancellationToken);
        if (user is null
            || user.Status != UserStatus.Active
            || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            throw new AuthenticationFailedException();
        }

        var now = clock.UtcNow;
        var token = tokens.Generate();
        var session = new UserSession(
            Guid.CreateVersion7(),
            user.Id,
            token.Hash,
            now,
            now.Add(settings.SessionLifetime));
        await sessions.AddAsync(session, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var principal = await sessions.GetActivePrincipalAsync(
            token.Hash,
            now,
            cancellationToken)
            ?? throw new AuthenticationFailedException();

        return new LoginResult(
            token.Value,
            session.ExpiresAt,
            new UserSessionView(
                principal.UserId,
                principal.Username,
                principal.DisplayName,
                principal.Role,
                principal.Permissions));
    }

    public async Task<AuthenticatedSession?> AuthenticateAsync(
        string? token,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var principal = await sessions.GetActivePrincipalAsync(
            tokens.Hash(token),
            clock.UtcNow,
            cancellationToken);
        return principal is null
            ? null
            : new AuthenticatedSession(
                principal.SessionId,
                principal.UserId,
                principal.Username,
                principal.DisplayName,
                principal.Role,
                principal.Permissions);
    }

    public async Task LogoutAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await sessions.GetByIdAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return;
        }

        session.Revoke(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
