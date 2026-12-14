using FlowPact.Domain.Entities;

namespace FlowPact.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}

public interface ISecretTokenService
{
    GeneratedSecretToken Generate();

    string Hash(string token);
}

public sealed record GeneratedSecretToken(string Value, string Hash);

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IAuditLogWriter
{
    void Add(
        Guid? actorUserId,
        string action,
        string objectType,
        string? objectId,
        IReadOnlyDictionary<string, object?>? detail = null);
}
