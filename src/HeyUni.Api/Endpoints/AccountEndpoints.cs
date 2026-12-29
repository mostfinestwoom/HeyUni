using HeyUni.Api.Security;
using HeyUni.Application;
using HeyUni.Domain;

namespace HeyUni.Api.Endpoints;

public static class AccountEndpoints
{
    public sealed record Me(Guid AccountId, string Alias, string? Avatar, string? University);
    public sealed record AccessOptions(bool Demo, University[] Universities, CareerArea[] Careers);
    public sealed record AccessToken(string Token);
    public sealed record AvatarEdit(string? Avatar);

    public static void MapAccounts(this IEndpointRouteBuilder api, string? demoLogin)
    {
        var auth = api.MapGroup("/auth").WithTags("Acceso").AllowAnonymous();
        auth.MapGet("/options", () => new AccessOptions(demoLogin is not null, AcademicCatalog.Universities, AcademicCatalog.Careers))
            .WithSummary("Universidades y carreras que se pueden elegir, y si hay cuenta de demostración");

        var credentials = auth.MapGroup("").RequireRateLimiting(RateLimits.Credentials);
        credentials.MapPost("/register", async (Registration registration, AccountService accounts, CancellationToken ct) =>
                Results.Created("/api/me", await accounts.Register(registration, ct)))
            .Produces<Registered>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Crea una cuenta y entrega, una sola vez, su código de recuperación");
        credentials.MapPost("/login", async (Credentials input, AccountService accounts, RateLimits limits, HttpContext http, CancellationToken ct) =>
            {
                limits.CountAttempt(input.Login);
                SessionAuthentication.SetCookie(http, await accounts.SignIn(input, ct));
                return Results.NoContent();
            }).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithSummary("Entra desde el navegador: la sesión viaja en una cookie HttpOnly");
        credentials.MapPost("/token", async (Credentials input, AccountService accounts, RateLimits limits, CancellationToken ct) =>
            {
                limits.CountAttempt(input.Login);
                return new AccessToken(await accounts.SignIn(input, ct));
            }).ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithSummary("Entra desde una app: devuelve la misma sesión para enviarla como Bearer");
        credentials.MapPost("/recover", async (Recovery input, AccountService accounts, RateLimits limits, CancellationToken ct) =>
            {
                limits.CountAttempt(input.Login);
                return await accounts.Recover(input, ct);
            }).ProducesProblem(StatusCodes.Status400BadRequest)
            .WithSummary("Cambia la contraseña con el código de recuperación y cierra todas las sesiones");
        if (demoLogin is not null)
            credentials.MapPost("/demo", async (AccountService accounts, HttpContext http, CancellationToken ct) =>
            {
                SessionAuthentication.SetCookie(http, await accounts.SignInAsDemo(demoLogin, ct));
                return Results.NoContent();
            }).Produces(StatusCodes.Status204NoContent).WithSummary("Entra en la cuenta de demostración");

        auth.MapPost("/logout", async (IAccountStore accounts, HttpContext http, CancellationToken ct) =>
            {
                if (SessionAuthentication.Token(http) is { } token) await accounts.CloseSession(Secret.HashOf(token), ct);
                SessionAuthentication.DeleteCookie(http);
                return Results.NoContent();
            }).Produces(StatusCodes.Status204NoContent).WithSummary("Cierra la sesión en el servidor");

        var me = api.MapGroup("/me").WithTags("Mi cuenta");
        me.MapGet("", async (HttpContext http, IAccountStore accounts, IAcademicStore academics, CancellationToken ct) =>
            {
                var actor = SessionAuthentication.Actor(http);
                var profile = await accounts.OwnProfile(actor.AccountId, ct);
                var university = actor.StudentId is null ? null : (await academics.Identity(Student.From(actor), ct)).UniversityName;
                return new Me(actor.AccountId, profile.Alias, profile.Avatar, university);
            }).WithSummary("Identidad de la sesión; university solo existe con vínculo académico");
        me.MapPut("/password", async (PasswordChange change, HttpContext http, AccountService accounts, CancellationToken ct) =>
            {
                await accounts.ChangePassword(SessionAuthentication.Actor(http), SessionAuthentication.Token(http)!, change, ct);
                return Results.NoContent();
            }).RequireRateLimiting(RateLimits.Credentials).Produces(StatusCodes.Status204NoContent)
            .WithSummary("Cambia la contraseña y cierra las demás sesiones");
        me.MapGet("/profile", (HttpContext http, IAccountStore accounts, CancellationToken ct) =>
            accounts.OwnProfile(SessionAuthentication.Actor(http).AccountId, ct));
        me.MapPut("/profile", (ProfileEdit edit, HttpContext http, AccountService accounts, CancellationToken ct) =>
                accounts.UpdateProfile(SessionAuthentication.Actor(http).AccountId, edit, ct))
            .ProducesProblem(StatusCodes.Status409Conflict).WithSummary("Exige la versión leída para no pisar otro cambio");
        me.MapPut("/avatar", async (AvatarEdit edit, HttpContext http, IAccountStore accounts, CancellationToken ct) =>
        {
            await accounts.SetAvatar(SessionAuthentication.Actor(http).AccountId, edit.Avatar, ct);
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent);

        var profiles = api.MapGroup("/profiles/{accountId:guid}").WithTags("Perfiles");
        profiles.MapGet("", (Guid accountId, HttpContext http, IAccountStore accounts, CancellationToken ct) =>
            accounts.VisibleProfile(SessionAuthentication.Actor(http).AccountId, accountId, ct))
            .ProducesProblem(StatusCodes.Status404NotFound).WithSummary("Solo visible si comparten una comunidad");
        profiles.MapGet("/activity", (Guid accountId, [AsParameters] PageQuery page, HttpContext http, IAccountStore accounts, CancellationToken ct) =>
            accounts.Activity(SessionAuthentication.Actor(http).AccountId, accountId, page.Cursor(), page.Size(), ct));
    }
}

/// <summary>Se devuelven tal cual los valores de <c>next</c> de la página anterior.</summary>
public sealed record PageQuery(DateTimeOffset? BeforeTime, Guid? BeforeId, long? BeforeScore, int? Limit)
{
    public int Size() => Limit is null ? 20 : Limit is >= 1 and <= 50 ? Limit.Value : throw Domain.HeyUniException.Invalid("invalid_page");

    public Cursor? Cursor() => (BeforeTime, BeforeId) switch
    {
        (null, null) => null,
        ({ } time, { } id) => new(time.UtcDateTime, id, BeforeScore),
        _ => throw Domain.HeyUniException.Invalid("invalid_page")
    };
}
