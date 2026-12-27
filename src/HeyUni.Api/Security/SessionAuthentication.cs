using System.Security.Claims;
using System.Text.Encodings.Web;
using HeyUni.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace HeyUni.Api.Security;

/// <summary>Un solo tipo de sesión con dos transportes: cookie para el navegador y cabecera Bearer para una app móvil.</summary>
public sealed class SessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IAccountStore accounts) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";
    private static readonly object ActorKey = new();

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Token(Context) is not { } token) return AuthenticateResult.NoResult();
        if (await accounts.UseSession(Secret.HashOf(token), Context.RequestAborted) is not { } actor)
            return AuthenticateResult.Fail("session_required");
        Context.Items[ActorKey] = actor;
        var identity = new ClaimsIdentity([new(ClaimTypes.NameIdentifier, actor.AccountId.ToString())], SchemeName);
        return AuthenticateResult.Success(new(new(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        Errors.Problem(StatusCodes.Status401Unauthorized, "session_required").ExecuteAsync(Context);

    public static Actor Actor(HttpContext context) => (Actor)context.Items[ActorKey]!;

    public static string? Token(HttpContext context) =>
        context.Request.Headers.Authorization.ToString() is ['B', 'e', 'a', 'r', 'e', 'r', ' ', .. var bearer]
            ? bearer
            : context.Request.Cookies[CookieName(context)];

    public static void SetCookie(HttpContext context, string token) =>
        context.Response.Cookies.Append(CookieName(context), token, Cookie(context, TimeSpan.FromDays(14)));

    public static void DeleteCookie(HttpContext context) =>
        context.Response.Cookies.Delete(CookieName(context), Cookie(context, null));

    // El prefijo __Host- hace que el navegador rechace la cookie si no es Secure o si la fija un subdominio.
    // Solo se omite en desarrollo, donde la página se sirve por HTTP.
    private static string CookieName(HttpContext context) => IsSecure(context) ? "__Host-heyuni" : "heyuni";
    private static bool IsSecure(HttpContext context) =>
        !context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();
    private static CookieOptions Cookie(HttpContext context, TimeSpan? age) => new()
    {
        HttpOnly = true, Secure = IsSecure(context), SameSite = SameSiteMode.Strict, Path = "/", MaxAge = age, IsEssential = true
    };
}
