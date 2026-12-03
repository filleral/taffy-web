using System.Collections.Concurrent;
using Taffy.Domain.Common;

namespace Taffy.Application.Abstractions.Messaging;

/// <summary>
/// Despachador: busca el handler en el contenedor, ejecuta los validadores registrados
/// y solo llama al handler si la petición es válida (pipeline de validación).
/// </summary>
public sealed class Sender(IServiceProvider serviceProvider) : ISender
{
    private static readonly ConcurrentDictionary<Type, RequestWrapperBase> Wrappers = new();

    public Task<Result<TResponse>> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wrapper = (RequestWrapper<TResponse>)Wrappers.GetOrAdd(
            request.GetType(),
            static type => (RequestWrapperBase)Activator.CreateInstance(
                typeof(RequestWrapperImpl<,>).MakeGenericType(type, typeof(TResponse)))!);

        return wrapper.Handle(request, serviceProvider, cancellationToken);
    }

    private abstract class RequestWrapperBase;

    private abstract class RequestWrapper<TResponse> : RequestWrapperBase
    {
        public abstract Task<Result<TResponse>> Handle(IRequest<TResponse> request, IServiceProvider provider, CancellationToken ct);
    }

    private sealed class RequestWrapperImpl<TRequest, TResponse> : RequestWrapper<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<Result<TResponse>> Handle(IRequest<TResponse> request, IServiceProvider provider, CancellationToken ct)
        {
            var typed = (TRequest)request;

            if (provider.GetService(typeof(IEnumerable<IValidator<TRequest>>)) is IEnumerable<IValidator<TRequest>> validators)
            {
                var errors = validators.SelectMany(v => v.Validate(typed)).ToList();
                if (errors.Count > 0)
                {
                    return Task.FromResult(Result<TResponse>.ValidationFailure(errors));
                }
            }

            var handler = (IRequestHandler<TRequest, TResponse>?)provider.GetService(typeof(IRequestHandler<TRequest, TResponse>))
                ?? throw new InvalidOperationException($"No hay handler registrado para {typeof(TRequest).Name}.");

            return handler.Handle(typed, ct);
        }
    }
}
