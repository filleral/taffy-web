using Taffy.Domain.Common;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.Domain.Entities;

public sealed class User : AuditableEntity
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly List<RefreshToken> _refreshTokens = [];

    private User() { } // EF Core

    public User(string fullName, string email, string? phone, string passwordHash, UserRole role)
    {
        FullName = fullName.Trim();
        Email = NormalizeEmail(email);
        Phone = phone?.Trim();
        PasswordHash = passwordHash;
        Role = role;
        IsActive = true;
        SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? Phone { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public int FailedLoginAttempts { get; private set; }
    public DateTimeOffset? LockoutEnd { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    /// <summary>Usuario de Instagram declarado por el cliente (sin @).</summary>
    public string? InstagramHandle { get; private set; }
    public LoyaltyStatus LoyaltyStatus { get; private set; }
    public DateTimeOffset? LoyaltyActivatedAt { get; private set; }

    /// <summary>Cambia cuando cambian credenciales o rol: invalida sesiones previas.</summary>
    public string SecurityStamp { get; private set; } = string.Empty;

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    /// <summary>"@Comidas_Taffy " → "comidas_taffy". Devuelve null si no es un usuario de Instagram válido.</summary>
    public static string? NormalizeInstagram(string? handle)
    {
        var h = handle?.Trim().TrimStart('@').ToLowerInvariant();
        if (string.IsNullOrEmpty(h) || h.Length > 30 || h.StartsWith('.') || h.EndsWith('.') || h.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        return h.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.') ? h : null;
    }

    /// <summary>El cliente dice que ya nos sigue: queda pendiente de que el negocio lo verifique.</summary>
    public Result RequestLoyalty(string handle)
    {
        if (LoyaltyStatus == LoyaltyStatus.Active)
        {
            return Result.Success();
        }

        if (NormalizeInstagram(handle) is not { } normalized)
        {
            return DomainErrors.Loyalty.InvalidInstagram;
        }

        InstagramHandle = normalized;
        LoyaltyStatus = LoyaltyStatus.PendingVerification;
        return Result.Success();
    }

    /// <summary>El negocio confirmó en Instagram que la cuenta nos sigue. Los sellos cuentan desde ahora.</summary>
    public Result ApproveLoyalty(DateTimeOffset now)
    {
        if (InstagramHandle is null)
        {
            return DomainErrors.Loyalty.NoRequest;
        }

        if (LoyaltyStatus != LoyaltyStatus.Active)
        {
            LoyaltyStatus = LoyaltyStatus.Active;
            LoyaltyActivatedAt = now;
        }

        return Result.Success();
    }

    public void RejectLoyalty()
    {
        LoyaltyStatus = LoyaltyStatus.Rejected;
        LoyaltyActivatedAt = null;
    }

    public bool IsLockedOut(DateTimeOffset now) => LockoutEnd is not null && LockoutEnd > now;

    public void RegisterFailedLogin(DateTimeOffset now)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts >= MaxFailedAttempts)
        {
            LockoutEnd = now.Add(LockoutDuration);
            FailedLoginAttempts = 0;
        }
    }

    public void RegisterSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginAttempts = 0;
        LockoutEnd = null;
        LastLoginAt = now;
    }

    public void ChangePassword(string newHash)
    {
        PasswordHash = newHash;
        SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public void ChangeRole(UserRole role)
    {
        Role = role;
        SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public void Deactivate()
    {
        IsActive = false;
        SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public void Activate() => IsActive = true;

    public RefreshToken AddRefreshToken(string tokenHash, string familyId, DateTimeOffset expiresAt, DateTimeOffset now, string? ip)
    {
        var token = new RefreshToken(Id, tokenHash, familyId, expiresAt, now, ip);
        _refreshTokens.Add(token);
        return token;
    }

    /// <summary>Detección de reutilización: si un token ya rotado se vuelve a usar, se revoca toda la familia.</summary>
    public void RevokeFamily(string familyId, DateTimeOffset now, string reason)
    {
        foreach (var token in _refreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt is null))
        {
            token.Revoke(now, reason);
        }
    }

    public void RevokeAllTokens(DateTimeOffset now, string reason)
    {
        foreach (var token in _refreshTokens.Where(t => t.RevokedAt is null))
        {
            token.Revoke(now, reason);
        }
    }
}
