namespace Taffy.Infrastructure.Services;

/// <summary>Zona de domicilios. Centro de Facatativá: 4.81367, -74.35453 (WGS84).</summary>
public sealed class DeliveryZoneOptions
{
    public const string Section = "DeliveryZone";

    public string City { get; init; } = "Facatativá";
    public double CenterLatitude { get; init; } = 4.81367;
    public double CenterLongitude { get; init; } = -74.35453;

    /// <summary>Radio de reparto en km desde el centro (cubre el casco urbano).</summary>
    public double RadiusKm { get; init; } = 5;

    /// <summary>Municipios vecinos que no se atienden (si aparecen en la dirección, se rechaza).</summary>
    public string[] BlockedPlaces { get; init; } =
    [
        "Madrid", "Mosquera", "Funza", "El Rosal", "Subachoque", "Zipacón", "Bojacá", "Albán", "Anolaima",
        "Cachipay", "La Vega", "Sasaima", "Tenjo", "Cota", "Chía", "Zipaquirá", "Soacha", "Bogotá D.C.", "Bogotá DC",
    ];
}
