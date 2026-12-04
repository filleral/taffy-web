using Taffy.Domain.Common;

namespace Taffy.Domain.Entities;

/// <summary>
/// Prueba de la autorización para tratar datos personales (Ley 1581 de 2012, Decreto 1377 de 2013):
/// quién aceptó, qué versión de la política, cuándo, desde dónde y por qué canal.
/// </summary>
public sealed class PolicyConsent : Entity
{
    /// <summary>Versión vigente de los textos legales. Cambiarla cuando cambien las políticas.</summary>
    public const string CurrentVersion = "2026-12-04";

    private PolicyConsent() { }

    public PolicyConsent(string subject, Guid? userId, Guid? orderId, string channel, DateTimeOffset acceptedAt, string? ipAddress)
    {
        Subject = subject.Trim().ToLowerInvariant();
        UserId = userId;
        OrderId = orderId;
        Channel = channel;
        PolicyVersion = CurrentVersion;
        AcceptedAt = acceptedAt;
        IpAddress = ipAddress is { Length: > 45 } ? ipAddress[..45] : ipAddress;
    }

    /// <summary>Correo o celular de quien aceptó.</summary>
    public string Subject { get; private set; } = string.Empty;
    public Guid? UserId { get; private set; }
    public Guid? OrderId { get; private set; }

    /// <summary>"registro" o "pedido".</summary>
    public string Channel { get; private set; } = string.Empty;
    public string PolicyVersion { get; private set; } = string.Empty;
    public DateTimeOffset AcceptedAt { get; private set; }
    public string? IpAddress { get; private set; }
}
