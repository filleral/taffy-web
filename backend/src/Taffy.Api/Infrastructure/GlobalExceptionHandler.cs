using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Taffy.Api.Infrastructure;

/// <summary>Nunca expone detalles internos (stack traces, SQL) al cliente.</summary>
internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problemDetails)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "El registro fue modificado por otra persona. Recarga e intenta de nuevo."),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Solicitud inválida."),
            OperationCanceledException => (499, "Solicitud cancelada."),
            _ => (StatusCodes.Status500InternalServerError, "Ocurrió un error inesperado."),
        };

        if (status >= 500)
        {
            logger.LogError(exception, "Error no controlado en {Path}", httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title },
        });
    }
}
