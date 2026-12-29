using Dapper;
using HeyUni.Application;

namespace HeyUni.Infrastructure;

internal sealed class CommunityStore(Database db) : ICommunityStore
{
    private const string CommentColumns =
        "c.id, c.author_account_id, c.author_alias, replica.account_avatar(c.author_account_id) as author_avatar, c.body, c.status, c.created_at, c.updated_at";

    public Task<List<Community>> Mine(Guid actor, CancellationToken ct) =>
        db.List<Community>("select id, name, description, rules, role from replica.my_communities(@actor)", new { actor }, ct);

    public Task<List<OpenCommunity>> Open(Guid actor, CancellationToken ct) =>
        db.List<OpenCommunity>("select id, name, description, rules, members from replica.open_communities(@actor)", new { actor }, ct);

    public Task<Guid> Create(Guid actor, CommunityDraft draft, CancellationToken ct) =>
        db.Single<Guid>("select replica.create_community(@actor, @Name, @Description, @Rules, @Open)",
            new { actor, draft.Name, draft.Description, draft.Rules, draft.Open }, ct);

    public Task Join(Guid actor, Guid community, CancellationToken ct) =>
        db.Execute("select replica.join_community(@actor, @community)", new { actor, community }, ct);

    public Task Leave(Guid actor, Guid community, CancellationToken ct) =>
        db.Execute("select replica.leave_community(@actor, @community)", new { actor, community }, ct);

    public Task<CommunityContext?> Context(Guid actor, Guid community, CancellationToken ct) =>
        db.Document<CommunityContext>("select replica.community_context(@actor, @community)", new { actor, community }, ct);

    public async Task<DailyReport> Report(Guid actor, Guid community, CancellationToken ct) =>
        (await db.Document<DailyReport>("select replica.community_report(@actor, @community)", new { actor, community }, ct))!;

    public async Task<Page<Post>> Feed(Guid actor, Guid community, FeedFilter filter, CancellationToken ct)
    {
        var rows = await db.List<Post>("""
            select d.id, d.author_account_id, d.author_alias, replica.account_avatar(d.author_account_id) as author_avatar,
                   d.title, d.body, d.created_at, d.status, d.comment_count, d.score, d.my_vote
            from replica.discover_posts(@actor, @community, @BeforeTime, @BeforeId, @rows, @TagId, @Query, @Order, @BeforeScore) d
            """, new
        {
            actor, community, filter.Before?.BeforeTime, filter.Before?.BeforeId, rows = filter.Limit + 1,
            filter.TagId, filter.Query, filter.Order, filter.Before?.BeforeScore
        }, ct);
        var page = Page<Post>.From(rows, filter.Limit, last => new(last.CreatedAt, last.Id, filter.Order == "score" ? last.Score : null));
        var tags = (await db.List<TagRow>("select post_id, id, name from replica.community_post_tags(@actor, @community, @posts)",
            new { actor, community, posts = page.Items.Select(post => post.Id).ToArray() }, ct)).ToLookup(row => row.PostId);
        return page with { Items = [.. page.Items.Select(post => post with { Tags = [.. tags[post.Id].Select(tag => new PostTag(tag.Id, tag.Name))] })] };
    }

    private sealed record TagRow(Guid PostId, Guid Id, string Name);

    public Task<Guid> Publish(Guid actor, Guid community, PostDraft draft, CancellationToken ct) =>
        db.Single<Guid>("select id from replica.create_tagged_community_post(@actor, @community, @RequestKey, @Title, @Body, @TagIds)",
            new { actor, community, draft.RequestKey, draft.Title, draft.Body, draft.TagIds }, ct);

    public Task EditPost(Guid actor, Guid community, Guid post, PostEdit edit, CancellationToken ct) => db.Transaction(async connection =>
    {
        await connection.ExecuteAsync(new CommandDefinition("select replica.edit_community_post(@actor, @community, @post, @Title, @Body)",
            new { actor, community, post, edit.Title, edit.Body }, cancellationToken: ct));
        return await connection.ExecuteAsync(new CommandDefinition("select replica.assign_post_tags(@actor, @community, @post, @TagIds)",
            new { actor, community, post, edit.TagIds }, cancellationToken: ct));
    }, ct);

    public Task DeletePost(Guid actor, Guid community, Guid post, CancellationToken ct) =>
        db.Execute("select replica.delete_community_post(@actor, @community, @post)", new { actor, community, post }, ct);

    public Task<VoteResult> Vote(Guid actor, Guid community, Guid post, int value, CancellationToken ct) =>
        db.Single<VoteResult>("select score, my_vote from replica.set_post_vote(@actor, @community, @post, @value)",
            new { actor, community, post, value }, ct);

    public Task<List<Comment>> Comments(Guid actor, Guid community, Guid post, CancellationToken ct) =>
        db.List<Comment>($"select {CommentColumns} from replica.community_comments(@actor, @community, @post) c",
            new { actor, community, post }, ct);

    public Task<Comment> AddComment(Guid actor, Guid community, Guid post, CommentDraft draft, CancellationToken ct) =>
        db.Single<Comment>($"select {CommentColumns} from replica.create_community_comment(@actor, @community, @post, @Body) c",
            new { actor, community, post, draft.Body }, ct);

    public Task<Comment> EditComment(Guid actor, Guid community, Guid comment, CommentDraft draft, CancellationToken ct) =>
        db.Single<Comment>($"select {CommentColumns} from replica.edit_community_comment(@actor, @community, @comment, @Body) c",
            new { actor, community, comment, draft.Body }, ct);

    public Task DeleteComment(Guid actor, Guid community, Guid comment, CancellationToken ct) =>
        db.Execute("select replica.delete_community_comment(@actor, @community, @comment)", new { actor, community, comment }, ct);

    public async Task<Administration> Administration(Guid actor, Guid community, CancellationToken ct) =>
        (await db.Document<Administration>("select replica.community_administration(@actor, @community)", new { actor, community }, ct))!;

    public Task Update(Guid actor, Guid community, CommunityEdit edit, CancellationToken ct) => db.Transaction(async connection =>
    {
        await connection.ExecuteAsync(new CommandDefinition(
            "select replica.update_community(@actor, @community, @Name, @Description, @Rules, @Version, @OfferingId)",
            new { actor, community, edit.Name, edit.Description, edit.Rules, edit.Version, edit.OfferingId }, cancellationToken: ct));
        return await connection.ExecuteAsync(new CommandDefinition("select replica.set_community_open(@actor, @community, @Open)",
            new { actor, community, edit.Open }, cancellationToken: ct));
    }, ct);

    public Task SetMember(Guid actor, Guid community, MemberEdit edit, CancellationToken ct) =>
        db.Execute("select replica.set_community_member(@actor, @community, @AccountId, null, @Role, @State)",
            new { actor, community, edit.AccountId, edit.Role, edit.State }, ct);

    public Task<string> Invitation(Guid actor, Guid community, bool renew, CancellationToken ct) =>
        db.Single<string>("select replica.community_invitation(@actor, @community, @renew)", new { actor, community, renew }, ct);

    public Task<Guid> AcceptInvitation(Guid actor, string code, CancellationToken ct) =>
        db.Single<Guid>("select replica.accept_invitation(@actor, @code)", new { actor, code }, ct);

    public async Task<List<Tag>> Tags(Guid actor, Guid community, CancellationToken ct) =>
        (await db.Document<List<Tag>>("select replica.community_tags(@actor, @community)", new { actor, community }, ct))!;

    public Task<Guid> SaveTag(Guid actor, Guid community, TagEdit edit, CancellationToken ct) =>
        db.Single<Guid>("select replica.save_community_tag(@actor, @community, @Id, @Name, @Active)",
            new { actor, community, edit.Id, edit.Name, edit.Active }, ct);

    public Task<Guid> ReportContent(Guid actor, Guid community, ReportDraft draft, CancellationToken ct) =>
        db.Single<Guid>("select replica.report_community_content(@actor, @community, @PostId, @CommentId, @Reason)",
            new { actor, community, draft.PostId, draft.CommentId, draft.Reason }, ct);

    // Esta función ya devuelve una fila de más.
    public async Task<Page<Report>> Reports(Guid actor, Guid community, string status, Cursor? before, int limit, CancellationToken ct) =>
        Page<Report>.From(await db.List<Report>("select * from replica.moderation_reports_page(@actor, @community, @status, @BeforeTime, @BeforeId, @limit)",
            new { actor, community, status, before?.BeforeTime, before?.BeforeId, limit }, ct), limit, row => new(row.CreatedAt, row.Id));

    public Task Resolve(Guid actor, Guid community, Guid report, ReportResolution resolution, CancellationToken ct) =>
        resolution.Hide
            ? db.Execute("select replica.hide_reported_content(@actor, @community, @report, @Note)",
                new { actor, community, report, resolution.Note }, ct)
            : db.Execute("select replica.resolve_community_report(@actor, @community, @report, @Decision, @Note)",
                new { actor, community, report, resolution.Decision, resolution.Note }, ct);
}
