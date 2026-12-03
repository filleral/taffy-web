using Taffy.Domain.Entities;

namespace Taffy.Application.Abstractions.Security;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public sealed record GeneratedRefreshToken(string RawToken, string TokenHash, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    GeneratedRefreshToken CreateRefreshToken();
    string HashRefreshToken(string rawToken);
}

/// <summary>Usuario autenticado de la petición actual.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    bool IsAdmin { get; }
    string? IpAddress { get; }
}
