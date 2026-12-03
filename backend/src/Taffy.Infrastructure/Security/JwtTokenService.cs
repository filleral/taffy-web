using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Entities;

namespace Taffy.Infrastructure.Security;

/// <summary>Nombres cortos de claims (MapInboundClaims = false en la API).</summary>
public static class ClaimNames
{
    public const string Role = "role";
    public const string Name = "name";
    public const string Subject = "sub";
}

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; init; } = "taffy-api";
    public string Audience { get; init; } = "taffy-web";

    /// <summary>Mínimo 32 bytes. NUNCA en appsettings: usar user-secrets, variables de entorno o Azure Key Vault.</summary>
    public string SigningKey { get; init; } = string.Empty;

    public int AccessTokenMinutes { get; init; } = 15;
    public int RefreshTokenDays { get; init; } = 7;

    public SymmetricSecurityKey GetKey()
    {
        var bytes = Encoding.UTF8.GetBytes(SigningKey);
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey debe tener al menos 32 bytes. Configúralo con user-secrets o variables de entorno.");
        }

        return new SymmetricSecurityKey(bytes);
    }
}

internal sealed class JwtTokenService(IOptions<JwtOptions> options, IClock clock) : ITokenService
{
    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateAccessToken(User user)
    {
        var now = clock.UtcNow;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(_options.GetKey(), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Name, user.FullName),
                new Claim(ClaimNames.Role, user.Role.ToString()),
            ]),
        };

        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }

    public GeneratedRefreshToken CreateRefreshToken()
    {
        // 64 bytes aleatorios criptográficamente seguros.
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return new GeneratedRefreshToken(raw, HashRefreshToken(raw), clock.UtcNow.AddDays(_options.RefreshTokenDays));
    }

    public string HashRefreshToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
