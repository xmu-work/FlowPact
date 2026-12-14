namespace FlowPact.Application.Authentication;

public sealed record LoginCommand(string Username, string Password);

public sealed record LoginResult(string Token, DateTimeOffset ExpiresAt, UserSessionView User);

public sealed record UserSessionView(
    Guid UserId,
    string Username,
    string DisplayName,
    string Role,
    IReadOnlyList<string> Permissions);

public sealed record AuthenticatedSession(
    Guid SessionId,
    Guid UserId,
    string Username,
    string DisplayName,
    string Role,
    IReadOnlyList<string> Permissions);

public sealed record AuthenticationSettings(TimeSpan SessionLifetime);
