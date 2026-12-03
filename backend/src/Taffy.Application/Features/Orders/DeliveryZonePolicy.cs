using System.Globalization;
using System.Text;
using Taffy.Application.Abstractions.Services;

namespace Taffy.Application.Features.Orders;

public sealed record DeliveryZoneSettings(
    string City,
    double CenterLatitude,
    double CenterLongitude,
    double RadiusKm,
    IReadOnlyList<string> BlockedPlaces);

/// <summary>
/// Regla de cobertura: domicilios solo en Facatativá.
/// 1) La dirección no puede mencionar otro municipio (Madrid, Mosquera, Funza, El Rosal…).
/// 2) Si el cliente compartió su ubicación, debe estar dentro del radio alrededor del centro de Facatativá.
/// </summary>
public sealed class DeliveryZonePolicy(DeliveryZoneSettings settings) : IDeliveryZone
{
    private const double EarthRadiusKm = 6371.0;
    private readonly string[] _blocked = settings.BlockedPlaces.Select(Normalize).Where(b => b.Length > 0).ToArray();

    public string City => settings.City;
    public double CenterLatitude => settings.CenterLatitude;
    public double CenterLongitude => settings.CenterLongitude;
    public double RadiusKm => settings.RadiusKm;

    public bool Accepts(string address, string neighborhood, string? reference, double? latitude, double? longitude)
    {
        var text = $" {Normalize($"{address} {neighborhood} {reference}")} ";
        if (_blocked.Any(place => text.Contains($" {place} ", StringComparison.Ordinal)))
        {
            return false;
        }

        if (latitude is { } lat && longitude is { } lng)
        {
            return DistanceKm(settings.CenterLatitude, settings.CenterLongitude, lat, lng) <= settings.RadiusKm;
        }

        return true;
    }

    /// <summary>Distancia en km entre dos coordenadas (fórmula de Haversine).</summary>
    public static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
    {
        static double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = (Math.Sin(dLat / 2) * Math.Sin(dLat / 2)) +
                (Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2));
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(a));
    }

    /// <summary>Minúsculas, sin tildes y solo letras/números separados por un espacio.</summary>
    private static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        var lastSpace = true;
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                sb.Append(c);
                lastSpace = false;
            }
            else if (!lastSpace)
            {
                sb.Append(' ');
                lastSpace = true;
            }
        }

        return sb.ToString().Trim();
    }
}
