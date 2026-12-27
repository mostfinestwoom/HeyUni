using HeyUni.Domain;

namespace HeyUni.Application;

/// <summary>Posición del último elemento leído. La paginación por cursor no se salta filas si llegan nuevas.</summary>
public sealed record Cursor(DateTime BeforeTime, Guid BeforeId, long? BeforeScore = null);

public sealed record Page<T>(IReadOnlyList<T> Items, Cursor? Next)
{
    /// <summary>Se pide una fila de más: si llega, hay otra página.</summary>
    public static Page<T> From(List<T> rows, int limit, Func<T, Cursor> cursor)
    {
        if (rows.Count <= limit) return new(rows, null);
        rows.RemoveRange(limit, rows.Count - limit);
        return new(rows, cursor(rows[^1]));
    }
}

public sealed record Community(Guid Id, string Name, string Description, string Rules, string Role);
public sealed record OpenCommunity(Guid Id, string Name, string Description, string Rules, long Members);
public sealed record CommunityContext(string SubjectName, string TermCode, string SectionCode);
public sealed record Tag(Guid Id, string Name, bool Active);
public sealed record PostTag(Guid Id, string Name);
public sealed record Post(Guid Id, Guid AuthorAccountId, string AuthorAlias, string? AuthorAvatar, string Title, string? Body,
    DateTime CreatedAt, string Status, long CommentCount, long Score, int MyVote)
{
    public IReadOnlyList<PostTag> Tags { get; init; } = [];
}
public sealed record PostCreated(Guid Id);
public sealed record VoteResult(long Score, int MyVote);
public sealed record Comment(Guid Id, Guid AuthorAccountId, string AuthorAlias, string? AuthorAvatar, string? Body,
    string Status, DateTime CreatedAt, DateTime UpdatedAt);

public sealed record DailyReport(long Produced, long Quota, long Staff, IReadOnlyList<RankedEmployee> Ranking);
public sealed record RankedEmployee(int Place, Guid AccountId, string Alias, string? Avatar, long Energy)
{
    public int Level => EmployeeLevel.From(Energy);
}

public sealed record Administration(CommunitySettings Community, IReadOnlyList<Member> Members, IReadOnlyList<Tag> Tags, Guid? OfferingId);
public sealed record CommunitySettings(Guid Id, string Name, string Description, string Rules, long Version, bool Open);
public sealed record Member(Guid AccountId, string Alias, string Role, string State);

public sealed record Report(Guid Id, Guid? PostId, Guid? CommentId, string Reason, string ReporterAlias, DateTime CreatedAt,
    string ContentAuthorAlias, string? Content, string ContentStatus, string Status);

public sealed class CommunityDraft(string name, string? description, string rules, bool open)
{
    public string Name { get; } = BoundedText.Require(name, 3, 100);
    public string Description { get; } = BoundedText.Require(description ?? "", 0, 1000);
    public string Rules { get; } = BoundedText.Require(rules, 1, 3000);
    public bool Open { get; } = open;
}

public sealed class CommunityEdit(string name, string? description, string rules, bool open, long version, Guid? offeringId)
{
    public string Name { get; } = BoundedText.Require(name, 3, 100);
    public string Description { get; } = BoundedText.Require(description ?? "", 0, 1000);
    public string Rules { get; } = BoundedText.Require(rules, 1, 3000);
    public bool Open { get; } = open;
    public long Version { get; } = version;
    public Guid? OfferingId { get; } = offeringId;
}

/// <summary>Se identifica al miembro por cuenta (ya está dentro) o por identificador (se le agrega).</summary>
public sealed class MemberEdit(Guid? accountId, string? login, string role, string state)
{
    public Guid? AccountId { get; } = accountId;
    public string? Login { get; } = accountId is null ? LoginIdentifier.Require(login) : null;
    public string Role { get; } = role;
    public string State { get; } = state;
}

public sealed class TagEdit(Guid? id, string name, bool active)
{
    public Guid? Id { get; } = id;
    public string Name { get; } = BoundedText.Require(name, 1, 40);
    public bool Active { get; } = active;
}

/// <summary>RequestKey identifica el envío: repetirlo tras un corte de red no publica dos veces.</summary>
public sealed class PostDraft(Guid requestKey, string title, string body, Guid[]? tagIds)
{
    public Guid RequestKey { get; } = requestKey != Guid.Empty ? requestKey : throw HeyUniException.Invalid("invalid_request");
    public string Title { get; } = BoundedText.Require(title, 3, 160);
    public string Body { get; } = BoundedText.Require(body, 1, 10_000);
    public Guid[] TagIds { get; } = tagIds ?? [];
}

public sealed class PostEdit(string title, string body, Guid[]? tagIds)
{
    public string Title { get; } = BoundedText.Require(title, 3, 160);
    public string Body { get; } = BoundedText.Require(body, 1, 10_000);
    public Guid[] TagIds { get; } = tagIds ?? [];
}

public sealed class CommentDraft(string body)
{
    public string Body { get; } = BoundedText.Require(body, 1, 5000);
}

public sealed class ReportDraft(Guid? postId, Guid? commentId, string reason)
{
    public Guid? PostId { get; } = postId;
    public Guid? CommentId { get; } = commentId;
    public string Reason { get; } = BoundedText.Require(reason, 3, 1000);
}

/// <summary>Hide oculta el contenido además de resolver; solo tiene sentido con RESOLVED.</summary>
public sealed class ReportResolution(string decision, string note, bool hide)
{
    public string Decision { get; } = hide && decision != "RESOLVED" ? throw HeyUniException.Invalid("invalid_request") : decision;
    public string Note { get; } = BoundedText.Require(note, 3, 1000);
    public bool Hide { get; } = hide;
}

public sealed record FeedFilter(string Query, string Order, Guid? TagId, Cursor? Before, int Limit);

/// <summary>Cada método es una función de PostgreSQL que comprueba los permisos del actor en su misma transacción.</summary>
public interface ICommunityStore
{
    Task<List<Community>> Mine(Guid actor, CancellationToken ct);
    Task<List<OpenCommunity>> Open(Guid actor, CancellationToken ct);
    Task<Guid> Create(Guid actor, CommunityDraft draft, CancellationToken ct);
    Task Join(Guid actor, Guid community, CancellationToken ct);
    Task Leave(Guid actor, Guid community, CancellationToken ct);
    Task<CommunityContext?> Context(Guid actor, Guid community, CancellationToken ct);
    Task<DailyReport> Report(Guid actor, Guid community, CancellationToken ct);

    Task<Page<Post>> Feed(Guid actor, Guid community, FeedFilter filter, CancellationToken ct);
    Task<Guid> Publish(Guid actor, Guid community, PostDraft draft, CancellationToken ct);
    Task EditPost(Guid actor, Guid community, Guid post, PostEdit edit, CancellationToken ct);
    Task DeletePost(Guid actor, Guid community, Guid post, CancellationToken ct);
    Task<VoteResult> Vote(Guid actor, Guid community, Guid post, int value, CancellationToken ct);

    Task<List<Comment>> Comments(Guid actor, Guid community, Guid post, CancellationToken ct);
    Task<Comment> AddComment(Guid actor, Guid community, Guid post, CommentDraft draft, CancellationToken ct);
    Task<Comment> EditComment(Guid actor, Guid community, Guid comment, CommentDraft draft, CancellationToken ct);
    Task DeleteComment(Guid actor, Guid community, Guid comment, CancellationToken ct);

    Task<Administration> Administration(Guid actor, Guid community, CancellationToken ct);
    Task Update(Guid actor, Guid community, CommunityEdit edit, CancellationToken ct);
    Task SetMember(Guid actor, Guid community, MemberEdit edit, CancellationToken ct);
    Task<List<Tag>> Tags(Guid actor, Guid community, CancellationToken ct);
    Task<Guid> SaveTag(Guid actor, Guid community, TagEdit edit, CancellationToken ct);

    Task<Guid> ReportContent(Guid actor, Guid community, ReportDraft draft, CancellationToken ct);
    Task<Page<Report>> Reports(Guid actor, Guid community, string status, Cursor? before, int limit, CancellationToken ct);
    Task Resolve(Guid actor, Guid community, Guid report, ReportResolution resolution, CancellationToken ct);
}
