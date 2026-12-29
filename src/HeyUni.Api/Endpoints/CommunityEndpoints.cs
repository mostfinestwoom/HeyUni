using HeyUni.Api.Security;
using HeyUni.Application;
using HeyUni.Domain;

namespace HeyUni.Api.Endpoints;

public static class CommunityEndpoints
{
    public sealed record Vote(int Value);

    public sealed record InvitationCode(string? Code);

    private static Guid Actor(HttpContext http) => SessionAuthentication.Actor(http).AccountId;

    public static void MapCommunities(this IEndpointRouteBuilder api)
    {
        api.MapGet("/me/communities", (HttpContext http, ICommunityStore store, CancellationToken ct) => store.Mine(Actor(http), ct)).WithTags("Comunidades");

        var all = api.MapGroup("/communities").WithTags("Comunidades");
        all.MapGet("", (HttpContext http, ICommunityStore store, CancellationToken ct) => store.Open(Actor(http), ct))
            .WithSummary("Comunidades abiertas a las que aún no perteneces");
        all.MapPost("", async (CommunityDraft draft, HttpContext http, ICommunityStore store, CancellationToken ct) =>
                Results.Created((string?)null, new PostCreated(await store.Create(Actor(http), draft, ct))))
            .Produces<PostCreated>(StatusCodes.Status201Created).WithSummary("Quien la crea queda como administrador");

        api.MapPost("/invitations", async (InvitationCode invitation, HttpContext http, ICommunityStore store, CancellationToken ct) =>
                new PostCreated(await store.AcceptInvitation(Actor(http), invitation.Code ?? "", ct))).WithTags("Comunidades")
            .ProducesProblem(StatusCodes.Status404NotFound).WithSummary("Unirse con el código de un enlace de invitación, aunque la comunidad sea cerrada");

        var one = all.MapGroup("/{community:guid}").ProducesProblem(StatusCodes.Status404NotFound);
        one.MapPut("", (Guid community, CommunityEdit edit, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.Update(Actor(http), community, edit, ct))).ProducesProblem(StatusCodes.Status409Conflict);
        one.MapPut("/membership", (Guid community, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.Join(Actor(http), community, ct))).WithSummary("Unirse a una comunidad abierta");
        one.MapDelete("/membership", (Guid community, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.Leave(Actor(http), community, ct))).WithSummary("Salir; el último administrador no puede dejar miembros solos");
        // Una comunidad sin materia vinculada responde 204.
        one.MapGet("/context", async (Guid community, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            await store.Context(Actor(http), community, ct) is { } context ? Results.Ok(context) : Results.NoContent()).Produces<CommunityContext>();
        one.MapGet("/report", (Guid community, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.Report(Actor(http), community, ct)).WithSummary("Informe de la jornada: cuota de energía y niveles");

        var posts = one.MapGroup("/posts").WithTags("Publicaciones");
        posts.MapGet("", (Guid community, string? query, string? order, Guid? tagId, [AsParameters] PageQuery page, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.Feed(Actor(http), community, new(BoundedText.Require(query ?? "", 0, 200), order ?? "recent", tagId, page.Cursor(), page.Size()), ct))
            .WithSummary("Buscar, filtrar por etiqueta y ordenar por fecha (recent) o utilidad (score)");
        posts.MapPost("", async (Guid community, PostDraft draft, HttpContext http, ICommunityStore store, CancellationToken ct) =>
                Results.Created((string?)null, new PostCreated(await store.Publish(Actor(http), community, draft, ct))))
            .Produces<PostCreated>(StatusCodes.Status201Created).WithSummary("Repetir el mismo requestKey no publica dos veces");
        posts.MapPut("/{post:guid}", (Guid community, Guid post, PostEdit edit, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.EditPost(Actor(http), community, post, edit, ct)));
        posts.MapDelete("/{post:guid}", (Guid community, Guid post, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.DeletePost(Actor(http), community, post, ct)));
        posts.MapPut("/{post:guid}/vote", (Guid community, Guid post, Vote vote, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.Vote(Actor(http), community, post, vote.Value, ct)).WithSummary("1 útil, -1 menos útil, 0 retirar el voto");
        posts.MapGet("/{post:guid}/comments", (Guid community, Guid post, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.Comments(Actor(http), community, post, ct));
        posts.MapPost("/{post:guid}/comments", async (Guid community, Guid post, CommentDraft draft, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Results.Created((string?)null, await store.AddComment(Actor(http), community, post, draft, ct))).Produces<Comment>(StatusCodes.Status201Created);

        var comments = one.MapGroup("/comments/{comment:guid}").WithTags("Publicaciones");
        comments.MapPut("", (Guid community, Guid comment, CommentDraft draft, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.EditComment(Actor(http), community, comment, draft, ct));
        comments.MapDelete("", (Guid community, Guid comment, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.DeleteComment(Actor(http), community, comment, ct)));

        var admin = one.MapGroup("").WithTags("Administración");
        admin.MapGet("/administration", (Guid community, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.Administration(Actor(http), community, ct));
        admin.MapPut("/members", (Guid community, MemberEdit edit, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.SetMember(Actor(http), community, edit, ct))).ProducesProblem(StatusCodes.Status409Conflict);
        admin.MapPost("/invitation", async (Guid community, bool? renew, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            new InvitationCode(await store.Invitation(Actor(http), community, renew ?? false, ct)))
            .WithSummary("Código de invitación vigente; renew=true lo cambia e invalida el anterior");
        admin.MapGet("/tags", (Guid community, HttpContext http, ICommunityStore store, CancellationToken ct) => store.Tags(Actor(http), community, ct));
        admin.MapPut("/tags", async (Guid community, TagEdit edit, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            new PostCreated(await store.SaveTag(Actor(http), community, edit, ct))).ProducesProblem(StatusCodes.Status409Conflict);

        var moderation = one.MapGroup("/reports").WithTags("Moderación");
        moderation.MapPost("", async (Guid community, ReportDraft draft, HttpContext http, ICommunityStore store, CancellationToken ct) =>
                Results.Created((string?)null, new PostCreated(await store.ReportContent(Actor(http), community, draft, ct))))
            .Produces<PostCreated>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict);
        moderation.MapGet("", (Guid community, string? status, [AsParameters] PageQuery page, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            store.Reports(Actor(http), community, status ?? "OPEN", page.Cursor(), page.Size(), ct)).WithSummary("Solo moderadores y administradores");
        moderation.MapPost("/{report:guid}/resolution", (Guid community, Guid report, ReportResolution resolution, HttpContext http, ICommunityStore store, CancellationToken ct) =>
            Done(store.Resolve(Actor(http), community, report, resolution, ct))).ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> Done(Task work)
    {
        await work;
        return Results.NoContent();
    }
}
