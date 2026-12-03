using System.Reflection;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Auth;

namespace Taffy.Application;

/// <summary>
/// Describe los servicios de la capa Application sin depender de ningún contenedor de DI.
/// El composition root (API) decide cómo registrarlos.
/// </summary>
public static class ApplicationServices
{
    public sealed record Registration(Type Service, Type Implementation);

    public static IReadOnlyList<Registration> Describe()
    {
        var registrations = new List<Registration>
        {
            new(typeof(ISender), typeof(Sender)),
            new(typeof(SessionIssuer), typeof(SessionIssuer)),
            new(typeof(Features.Orders.PaymentReconciler), typeof(Features.Orders.PaymentReconciler)),
            new(typeof(Features.Orders.StockRestorer), typeof(Features.Orders.StockRestorer)),
            new(typeof(Features.Store.SaleRecorder), typeof(Features.Store.SaleRecorder)),
            new(typeof(Features.Store.ClosingCalculator), typeof(Features.Store.ClosingCalculator)),
        };

        var openTypes = new[] { typeof(IRequestHandler<,>), typeof(IValidator<>) };

        foreach (var type in Assembly.GetExecutingAssembly().GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }))
        {
            foreach (var iface in type.GetInterfaces().Where(i => i.IsGenericType && openTypes.Contains(i.GetGenericTypeDefinition())))
            {
                registrations.Add(new Registration(iface, type));
            }
        }

        return registrations;
    }
}
