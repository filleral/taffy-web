namespace Taffy.Application.Abstractions.Services;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>Reglas del negocio configurables sin recompilar.</summary>
public interface IBusinessSettings
{
    decimal DeliveryFee { get; }
}
