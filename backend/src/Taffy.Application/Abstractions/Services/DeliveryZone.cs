namespace Taffy.Application.Abstractions.Services;

/// <summary>Zona de cobertura de domicilios (hoy: solo Facatativá).</summary>
public interface IDeliveryZone
{
    string City { get; }
    double CenterLatitude { get; }
    double CenterLongitude { get; }
    double RadiusKm { get; }

    /// <summary>True si la dirección no menciona otro municipio y, si hay coordenadas, están dentro del radio.</summary>
    bool Accepts(string address, string neighborhood, string? reference, double? latitude, double? longitude);
}
