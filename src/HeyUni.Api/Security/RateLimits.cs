using System.Threading.RateLimiting;
using HeyUni.Domain;

namespace HeyUni.Api.Security;

/// <summary>
/// Límites de peticiones. El de IP frena a quien prueba muchas cuentas; el de cuenta, a quien reparte los intentos entre muchas IP.
/// shortcut: contadores en memoria de un solo proceso, moverlos a un almacén compartido al usar varias instancias.
/// </summary>
public sealed class RateLimits(IConfiguration configuration) : IDisposable
{
    public const string Credentials = "credentials";

    private readonly PartitionedRateLimiter<string> logins = PartitionedRateLimiter.Create<string, string>(login =>
        RateLimitPartition.GetFixedWindowLimiter(login, _ => Window(configuration.GetValue("RateLimits:LoginPer5Minutes", 10), 5)));

    public void CountAttempt(string? login)
    {
        if (LoginIdentifier.Normalize(login) is not { } account) return;
        using var lease = logins.AttemptAcquire(account);
        if (!lease.IsAcquired) throw new TooManyAttemptsException();
    }

    public void Dispose() => logins.Dispose();

    public static void Configure(Microsoft.AspNetCore.RateLimiting.RateLimiterOptions options, IConfiguration configuration)
    {
        options.OnRejected = async (context, _) => await Reject().ExecuteAsync(context.HttpContext);
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => context.Request.Path.StartsWithSegments("/api")
            ? RateLimitPartition.GetFixedWindowLimiter(Client(context), _ => Window(configuration.GetValue("RateLimits:ApiPerMinute", 300), 1))
            : RateLimitPartition.GetNoLimiter(""));
        options.AddPolicy(Credentials, context =>
            RateLimitPartition.GetFixedWindowLimiter(Client(context), _ => Window(configuration.GetValue("RateLimits:CredentialsPerMinute", 10), 1)));
    }

    public static IResult Reject() => Errors.Problem(StatusCodes.Status429TooManyRequests, "too_many_attempts");

    private static string Client(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "";
    private static FixedWindowRateLimiterOptions Window(int permits, int minutes) =>
        new() { PermitLimit = permits, Window = TimeSpan.FromMinutes(minutes) };
}

public sealed class TooManyAttemptsException : Exception;
