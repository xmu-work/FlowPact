using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FlowPact.Application.Abstractions;

namespace FlowPact.Infrastructure.Security;

public sealed class SecretTokenService : ISecretTokenService
{
    public GeneratedSecretToken Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var value = Base64Url.EncodeToString(bytes);
        return new GeneratedSecretToken(value, Hash(value));
    }

    public string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexStringLower(hash);
    }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
