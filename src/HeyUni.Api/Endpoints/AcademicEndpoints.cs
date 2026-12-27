using HeyUni.Api.Security;
using HeyUni.Application;

namespace HeyUni.Api.Endpoints;

public static class AcademicEndpoints
{
    private static Student Student(HttpContext http) => Application.Student.From(SessionAuthentication.Actor(http));

    public static void MapAcademics(this IEndpointRouteBuilder api)
    {
        var me = api.MapGroup("/me").WithTags("Biblioteca y tienda").ProducesProblem(StatusCodes.Status403Forbidden);
        me.MapGet("/library", (HttpContext http, IAcademicStore store, CancellationToken ct) => store.Library(Student(http), ct));
        me.MapGet("/library/{offering:guid}", (Guid offering, HttpContext http, IAcademicStore store, CancellationToken ct) =>
            store.Detail(Student(http), offering, ct)).ProducesProblem(StatusCodes.Status404NotFound);
        me.MapGet("/merits", (HttpContext http, IAcademicStore store, CancellationToken ct) => store.Merits(Student(http), ct));
        me.MapGet("/store", (HttpContext http, IAcademicStore store, CancellationToken ct) => store.Store(Student(http), ct))
            .WithSummary("Saldo, catálogo y cupones");
        me.MapPost("/store/redemptions", (Redemption redemption, HttpContext http, IAcademicStore store, CancellationToken ct) =>
                store.Redeem(Student(http), redemption, ct)).ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Canje idempotente: repetir la misma clave devuelve el mismo cupón sin volver a cobrar");
    }
}
