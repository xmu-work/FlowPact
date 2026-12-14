using FlowPact.Application.Abstractions;
using FlowPact.Application.Common;
using FlowPact.Application.Security;
using FlowPact.Domain.Entities;

namespace FlowPact.Application.Authentication;

public sealed class AuthenticationService(
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    ISecretTokenService tokens,
    IClock clock,
    IUnitOfWork unitOfWork,
    AuthenticationSettings settings,
    IAuditLogWriter auditLogs)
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
        auditLogs.Add(
            user.Id,
            "auth.login",
            "User",
            user.Id.ToString(),
            new Dictionary<string, object?> { ["username"] = user.Username });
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
        auditLogs.Add(
            session.UserId,
            "auth.logout",
            "User",
            session.UserId.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ChangePasswordAsync(
        AuthenticatedSession session,
        string? currentPassword,
        string? newPassword,
        CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(session.UserId, cancellationToken)
            ?? throw new AuthenticationFailedException();
        if (string.IsNullOrEmpty(currentPassword)
            || !passwordHasher.Verify(currentPassword, user.PasswordHash))
        {
            throw new ValidationFailedException("当前密码不正确。");
        }

        PasswordPolicy.Validate(newPassword, "newPassword");
        if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            throw new ValidationFailedException("新密码不能与当前密码相同。");
        }

        var now = clock.UtcNow;
        user.ChangePassword(passwordHasher.Hash(newPassword!), now);
        await sessions.RevokeOtherSessionsAsync(
            user.Id,
            session.SessionId,
            now,
            cancellationToken);
        auditLogs.Add(
            user.Id,
            "auth.password.change",
            "User",
            user.Id.ToString());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
