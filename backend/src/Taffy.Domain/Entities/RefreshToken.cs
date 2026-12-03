using Taffy.Domain.Common;

namespace Taffy.Domain.Entities;

/// <summary>
/// Refresh token rotativo. Solo se guarda el hash SHA-256: si la base de datos se filtra,
/// los tokens no se pueden usar.
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken() { } // EF Core

    internal RefreshToken(Guid userId, string tokenHash, string familyId, DateTimeOffset expiresAt, DateTimeOffset createdAt, string? createdByIp)
    {
        UserId = userId;
        TokenHash = tokenHash;
        FamilyId = familyId;
        ExpiresAt = expiresAt;
        CreatedAt = createdAt;
        CreatedByIp = createdByIp;
    }

    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public string FamilyId { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedByIp { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }
    public string? ReplacedByHash { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTimeOffset now, string reason, string? replacedByHash = null)
    {
        RevokedAt = now;
        RevokedReason = reason;
        ReplacedByHash = replacedByHash;
    }
}
