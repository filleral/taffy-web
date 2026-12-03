using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Entities;

namespace Taffy.Infrastructure.Payments;

public sealed class MercadoPagoOptions
{
    public const string Section = "MercadoPago";

    public bool Enabled { get; init; }

    /// <summary>Access token (APP_USR-... o TEST-...). SECRETO: user-secrets / Key Vault.</summary>
    public string AccessToken { get; init; } = string.Empty;

    /// <summary>Clave secreta de webhooks (panel de Mercado Pago → Webhooks). SECRETO.</summary>
    public string WebhookSecret { get; init; } = string.Empty;

    /// <summary>URL pública de la API (para notification_url). Ej: https://api.comidastaffy.com</summary>
    public string PublicApiUrl { get; init; } = string.Empty;

    /// <summary>URL pública de la web (para volver después de pagar). Ej: https://comidastaffy.com</summary>
    public string FrontendUrl { get; init; } = string.Empty;

    /// <summary>Tarifa vigente publicada por Mercado Pago Colombia (dinero inmediato). Ajustable sin recompilar.</summary>
    public decimal FeePercent { get; init; } = 3.29m;
    public decimal FeeFixed { get; init; } = 800m;
    public decimal FeeVatPercent { get; init; } = 19m;
    public bool PassFeeToCustomer { get; init; } = true;

    public string StatementDescriptor { get; init; } = "COMIDAS TAFFY";
}

internal sealed class MercadoPagoSettings(IOptions<MercadoPagoOptions> options) : IPaymentSettings
{
    private MercadoPagoOptions O => options.Value;

    public bool OnlineEnabled => O.Enabled && !string.IsNullOrWhiteSpace(O.AccessToken);
    public decimal FeePercent => O.FeePercent;
    public decimal FeeFixed => O.FeeFixed;
    public decimal FeeVatPercent => O.FeeVatPercent;
    public bool PassFeeToCustomer => O.PassFeeToCustomer;
}

internal sealed class TrackingCodeGenerator : ITrackingCodeGenerator
{
    // 16 bytes = 128 bits de aleatoriedad: imposible de adivinar por fuerza bruta.
    public string NewCode() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>
/// Integración con Mercado Pago Checkout Pro. La web nunca toca datos de tarjeta: el cliente
/// paga en la página segura de Mercado Pago (tarjeta de crédito/débito, PSE, Efecty, saldo MP).
/// </summary>
internal sealed class MercadoPagoGateway(HttpClient http, IOptions<MercadoPagoOptions> options) : IPaymentGateway
{
    private MercadoPagoOptions O => options.Value;

    public async Task<CheckoutSession> CreateCheckoutAsync(Order order, string? payerEmail, CancellationToken ct)
    {
        var items = order.Items
            .Select(i => new PreferenceItem(i.ProductId.ToString(), i.ProductName, i.Quantity, i.UnitPrice))
            .ToList();

        if (order.DeliveryFee > 0)
        {
            items.Add(new PreferenceItem("domicilio", "Domicilio", 1, order.DeliveryFee));
        }

        if (order.PaymentFee > 0)
        {
            items.Add(new PreferenceItem("comision-pago", "Comisión pago en línea", 1, order.PaymentFee));
        }

        var returnUrl = $"{O.FrontendUrl.TrimEnd('/')}/pedido/seguimiento/{order.TrackingCode}";
        var body = new PreferenceRequest(
            items,
            new Payer(order.GuestName ?? order.User?.FullName, payerEmail),
            new BackUrls(returnUrl, returnUrl, returnUrl),
            AutoReturn: "approved",
            ExternalReference: order.Id.ToString(),
            NotificationUrl: string.IsNullOrWhiteSpace(O.PublicApiUrl) ? null : $"{O.PublicApiUrl.TrimEnd('/')}/api/payments/mercadopago/webhook",
            StatementDescriptor: O.StatementDescriptor,
            Expires: true,
            ExpirationDateTo: DateTimeOffset.UtcNow.AddHours(24).ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture));

        using var request = new HttpRequestMessage(HttpMethod.Post, "checkout/preferences") { Content = JsonContent.Create(body) };
        Authorize(request);
        request.Headers.Add("X-Idempotency-Key", Guid.NewGuid().ToString());

        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<PreferenceResponse>(ct)
            ?? throw new HttpRequestException("Respuesta vacía de Mercado Pago.");

        var url = O.AccessToken.StartsWith("TEST-", StringComparison.Ordinal) && created.SandboxInitPoint is not null
            ? created.SandboxInitPoint
            : created.InitPoint;
        return new CheckoutSession(url, created.Id);
    }

    public async Task<GatewayPayment?> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/payments/{Uri.EscapeDataString(paymentId)}");
        Authorize(request);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var p = await response.Content.ReadFromJsonAsync<PaymentResponse>(ct);
        return p is null ? null : Map(p);
    }

    public async Task<GatewayPayment?> FindLatestPaymentAsync(Guid orderId, CancellationToken ct)
    {
        var url = $"v1/payments/search?external_reference={orderId}&sort=date_created&criteria=desc&limit=10";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        Authorize(request);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var search = await response.Content.ReadFromJsonAsync<PaymentSearchResponse>(ct);
        var payments = search?.Results ?? [];

        // Si alguno quedó aprobado, ese manda; si no, el más reciente.
        var best = payments.FirstOrDefault(p => p.Status == "approved") ?? (payments.Count > 0 ? payments[0] : null);
        return best is null ? null : Map(best);
    }

    private void Authorize(HttpRequestMessage request) =>
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", O.AccessToken);

    private static GatewayPayment Map(PaymentResponse p) => new(
        p.Id.ToString(CultureInfo.InvariantCulture),
        p.Status switch
        {
            "approved" => GatewayPaymentStatus.Approved,
            "rejected" or "cancelled" => GatewayPaymentStatus.Rejected,
            "refunded" or "charged_back" => GatewayPaymentStatus.Refunded,
            _ => GatewayPaymentStatus.Pending,
        },
        p.TransactionAmount,
        Guid.TryParse(p.ExternalReference, out var id) ? id : null,
        p.CurrencyId ?? string.Empty);

    // ---------- Contratos JSON de Mercado Pago ----------

    private sealed record PreferenceItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("quantity")] int Quantity,
        [property: JsonPropertyName("unit_price")] decimal UnitPrice,
        [property: JsonPropertyName("currency_id")] string CurrencyId = "COP");

    private sealed record Payer(
        [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
        [property: JsonPropertyName("email"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Email);

    private sealed record BackUrls(
        [property: JsonPropertyName("success")] string Success,
        [property: JsonPropertyName("pending")] string Pending,
        [property: JsonPropertyName("failure")] string Failure);

    private sealed record PreferenceRequest(
        [property: JsonPropertyName("items")] IReadOnlyList<PreferenceItem> Items,
        [property: JsonPropertyName("payer")] Payer Payer,
        [property: JsonPropertyName("back_urls")] BackUrls BackUrls,
        [property: JsonPropertyName("auto_return")] string AutoReturn,
        [property: JsonPropertyName("external_reference")] string ExternalReference,
        [property: JsonPropertyName("notification_url"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NotificationUrl,
        [property: JsonPropertyName("statement_descriptor")] string StatementDescriptor,
        [property: JsonPropertyName("expires")] bool Expires,
        [property: JsonPropertyName("expiration_date_to")] string ExpirationDateTo);

    private sealed record PreferenceResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("init_point")] string InitPoint,
        [property: JsonPropertyName("sandbox_init_point")] string? SandboxInitPoint);

    private sealed record PaymentResponse(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("transaction_amount")] decimal TransactionAmount,
        [property: JsonPropertyName("external_reference")] string? ExternalReference,
        [property: JsonPropertyName("currency_id")] string? CurrencyId = null);

    private sealed record PaymentSearchResponse(
        [property: JsonPropertyName("results")] IReadOnlyList<PaymentResponse>? Results);
}

/// <summary>
/// Valida la firma x-signature de los webhooks de Mercado Pago (HMAC-SHA256).
/// Plantilla oficial: "id:{data.id};request-id:{x-request-id};ts:{ts};"
/// </summary>
public sealed class MercadoPagoSignatureValidator(IOptions<MercadoPagoOptions> options)
{
    public bool IsValid(string? signatureHeader, string? requestId, string? dataId)
    {
        var secret = options.Value.WebhookSecret;
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrWhiteSpace(dataId))
        {
            return false;
        }

        string? ts = null, v1 = null;
        foreach (var part in signatureHeader.Split(','))
        {
            var kv = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (kv.Length != 2)
            {
                continue;
            }

            if (kv[0] == "ts") { ts = kv[1]; }
            else if (kv[0] == "v1") { v1 = kv[1]; }
        }

        if (ts is null || v1 is null)
        {
            return false;
        }

        var id = dataId.All(char.IsAsciiLetterOrDigit) ? dataId.ToLowerInvariant() : dataId;
        var manifest = new StringBuilder();
        manifest.Append(CultureInfo.InvariantCulture, $"id:{id};");
        if (!string.IsNullOrWhiteSpace(requestId))
        {
            manifest.Append(CultureInfo.InvariantCulture, $"request-id:{requestId};");
        }

        manifest.Append(CultureInfo.InvariantCulture, $"ts:{ts};");

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest.ToString()));
        byte[] received;
        try
        {
            received = Convert.FromHexString(v1);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
