using Taffy.Domain.Common;

namespace Taffy.Application.Abstractions.Messaging;

// CQRS ligero propio (sin MediatR): commands cambian estado, queries solo leen.

public interface IRequest<TResponse>;

public interface ICommand<TResponse> : IRequest<TResponse>;

public interface IQuery<TResponse> : IRequest<TResponse>;

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<Result<TResponse>> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>Validador de una petición. Devuelve la lista de errores (vacía si es válida).</summary>
public interface IValidator<in TRequest>
{
    IEnumerable<Error> Validate(TRequest request);
}

public interface ISender
{
    Task<Result<TResponse>> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

/// <summary>Representa "sin valor" para commands que no devuelven datos.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value;
}
