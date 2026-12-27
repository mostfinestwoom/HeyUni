using HeyUni.Api.Security;
using HeyUni.Domain;
using Microsoft.AspNetCore.Diagnostics;

namespace HeyUni.Api;

/// <summary>Todos los errores salen como application/problem+json con un código estable que el cliente traduce.</summary>
public sealed class Errors(ILogger<Errors> logger) : IExceptionHandler
{
    public static IResult Problem(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var result = exception switch
        {
            HeyUniException failure => Problem(failure.Kind switch
            {
                FailureKind.Invalid => StatusCodes.Status400BadRequest,
                FailureKind.Unauthenticated => StatusCodes.Status401Unauthorized,
                FailureKind.Forbidden => StatusCodes.Status403Forbidden,
                FailureKind.Unavailable => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status409Conflict
            }, failure.Code),
            TooManyAttemptsException => RateLimits.Reject(),
            BadHttpRequestException bad => Problem(bad.StatusCode, "invalid_request"),
            _ => null
        };
        if (result is null)
        {
            // La causa se queda en el registro del servidor; el cliente solo recibe un código genérico.
            logger.LogError(exception, "Error no controlado en {Method} {Path}", context.Request.Method, context.Request.Path);
            result = Problem(StatusCodes.Status500InternalServerError, "server_error");
        }
        await result.ExecuteAsync(context);
        return true;
    }
}
