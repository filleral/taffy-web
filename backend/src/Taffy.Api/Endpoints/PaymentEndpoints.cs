using System.Text.Json;
using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Orders;
using Taffy.Infrastructure.Payments;

namespace Taffy.Api.Endpoints;

internal static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/delivery/zone", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetDeliveryZoneQuery(), ct)).ToHttp())
            .WithTags("Domicilios").AllowAnonymous();

        var group = app.MapGroup("/api/payments").WithTags("Pagos").AllowAnonymous();

        // Tarifas vigentes para mostrar la comisión ANTES de que el cliente confirme (requisito de información previa).
        group.MapGet("/options", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetPaymentOptionsQuery(), ct)).ToHttp());

        // Webhook de Mercado Pago. Solo se procesa si la firma HMAC es válida y el estado real
        // del pago se consulta directamente a la API de Mercado Pago.
        group.MapPost("/mercadopago/webhook", async (HttpRequest request, ISender sender, MercadoPagoSignatureValidator validator,
            ILoggerFactory logs, CancellationToken ct) =>
        {
            var dataId = request.Query["data.id"].ToString();
            var type = request.Query["type"].ToString();

            if (string.IsNullOrEmpty(dataId) && request.ContentLength is > 0 and < 16_384)
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
                    if (doc.RootElement.TryGetProperty("data", out var data) && data.TryGetProperty("id", out var idEl))
                    {
                        dataId = idEl.ToString();
                    }

                    if (doc.RootElement.TryGetProperty("type", out var typeEl))
                    {
                        type = typeEl.GetString() ?? type;
                    }
                }
                catch (JsonException)
                {
                    return Results.BadRequest();
                }
            }

            if (!validator.IsValid(request.Headers["x-signature"], request.Headers["x-request-id"], dataId))
            {
                logs.CreateLogger("MercadoPago").LogWarning("Webhook de Mercado Pago con firma inválida.");
                return Results.Unauthorized();
            }

            if (type == "payment")
            {
                await sender.Send(new ProcessPaymentNotificationCommand(dataId), ct);
            }

            return Results.Ok();
        }).DisableRateLimiting();
    }
}
