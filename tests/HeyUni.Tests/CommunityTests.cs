using System.Net;
using HeyUni.Application;
using HeyUni.Infrastructure;

namespace HeyUni.Tests;

public class CommunityTests(TestApp app)
{
    private static readonly HttpMethod Get = HttpMethod.Get, Put = HttpMethod.Put, Post = HttpMethod.Post, Delete = HttpMethod.Delete;
    private const HttpStatusCode NotFound = HttpStatusCode.NotFound, Conflict = HttpStatusCode.Conflict, BadRequest = HttpStatusCode.BadRequest;

    [Fact]
    public async Task Outsiders_cannot_read_or_write_through_direct_routes()
    {
        var owner = await app.Register(); var outsider = await app.Register();
        var community = await owner.Community(); var post = await owner.Post(community);
        await outsider.Http.Rejects(NotFound, "unavailable", Get, $"{community}/posts");
        await outsider.Http.Rejects(NotFound, "unavailable", Get, $"{community}/posts/{post}/comments");
        await outsider.Http.Rejects(NotFound, "unavailable", Get, $"{community}/report");
        await outsider.Http.Rejects(NotFound, "unavailable", Post, $"{community}/posts", new { requestKey = Guid.NewGuid(), title = "Intruso", body = "x" });
        await outsider.Http.Rejects(NotFound, "unavailable", Get, $"/api/profiles/{owner.Id}");
    }

    [Fact]
    public async Task Joining_respects_closed_communities_and_removed_members()
    {
        var owner = await app.Register(); var guest = await app.Register();
        var community = await owner.Community(guest);
        Assert.Equal("MEMBER", Assert.Single(await guest.Http.Get<List<Community>>("/api/me/communities")).Role);
        await owner.Http.Send(Put, $"{community}/members", new { accountId = guest.Id, role = "MEMBER", state = "REMOVED" });
        await guest.Http.Rejects(NotFound, "unavailable", Put, $"{community}/membership");
        Assert.DoesNotContain(await guest.Http.Get<List<OpenCommunity>>("/api/communities"), open => community.EndsWith(open.Id.ToString()));

        var closed = await owner.Http.Post<Item>("/api/communities", new { name = "Cerrada", rules = "Respeto", open = false });
        await guest.Http.Rejects(NotFound, "unavailable", Put, $"/api/communities/{closed.Id}/membership");
        Assert.Empty(await guest.Http.Get<List<Community>>("/api/me/communities"));
    }

    [Fact]
    public async Task Invitation_opens_a_closed_community_but_not_to_removed_members()
    {
        var owner = await app.Register(); var guest = await app.Register(); var late = await app.Register();
        var closed = await owner.Http.Post<Item>("/api/communities", new { name = "Cerrada", rules = "Respeto", open = false });
        var path = $"/api/communities/{closed.Id}";
        await guest.Http.Rejects(NotFound, "unavailable", Post, $"{path}/invitation", new { });
        var invitation = await owner.Http.Post<Invitation>($"{path}/invitation", new { });
        Assert.Equal(invitation, await owner.Http.Post<Invitation>($"{path}/invitation", new { }));
        await guest.Http.Rejects(NotFound, "unavailable", Post, "/api/invitations", new { code = "inventado" });
        await guest.Http.Rejects(NotFound, "unavailable", Post, "/api/invitations", new { });

        Assert.Equal(closed.Id, (await guest.Http.Post<Item>("/api/invitations", invitation)).Id);
        Assert.Equal("MEMBER", Assert.Single(await guest.Http.Get<List<Community>>("/api/me/communities")).Role);
        await guest.Http.Rejects(NotFound, "unavailable", Post, $"{path}/invitation", new { });

        await owner.Http.Send(Put, $"{path}/members", new { accountId = guest.Id, role = "MEMBER", state = "REMOVED" });
        await guest.Http.Rejects(NotFound, "unavailable", Post, "/api/invitations", invitation);
        Assert.NotEqual(invitation, await owner.Http.Post<Invitation>($"{path}/invitation?renew=true", new { }));
        await late.Http.Rejects(NotFound, "unavailable", Post, "/api/invitations", invitation);
    }

    [Fact]
    public async Task Nobody_can_be_added_by_their_card()
    {
        var owner = await app.Register(); var target = await app.Register();
        var community = await owner.Community();
        var response = await owner.Http.Try(Put, $"{community}/members", new { login = target.Login, role = "MEMBER", state = "ACTIVE" });
        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(await target.Http.Get<List<Community>>("/api/me/communities"));
    }

    private sealed record Invitation(string Code);

    [Fact]
    public async Task Last_administrator_cannot_leave_members_behind()
    {
        var owner = await app.Register(); var member = await app.Register();
        var community = await owner.Community(member);
        await owner.Http.Rejects(Conflict, "last_administrator", Delete, $"{community}/membership");
        await member.Http.Send(Delete, $"{community}/membership");
        await owner.Http.Send(Delete, $"{community}/membership");
        Assert.False(await app.Sql<bool>("select active from replica.community where id = @id", new { id = Guid.Parse(community[^36..]) }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Simultaneous_departures_always_leave_an_administrator(bool leaving)
    {
        var first = await app.Register(); var second = await app.Register(); var member = await app.Register();
        var community = await first.Community(second, member);
        await first.Http.Send(Put, $"{community}/members", new { accountId = second.Id, role = "ADMIN", state = "ACTIVE" });

        // O salen los dos a la vez, o cada uno degrada al otro a la vez.
        var results = await Task.WhenAll(
            leaving ? first.Http.Try(Delete, $"{community}/membership") : first.Http.Try(Put, $"{community}/members", new { accountId = second.Id, role = "MEMBER", state = "ACTIVE" }),
            leaving ? second.Http.Try(Delete, $"{community}/membership") : second.Http.Try(Put, $"{community}/members", new { accountId = first.Id, role = "MEMBER", state = "ACTIVE" }));

        Assert.Single(results, result => result.IsSuccessStatusCode);
        Assert.Equal(1, await app.Sql<int>("select count(*) from replica.community_membership where community_id = @id and role = 'ADMIN' and active", new { id = Guid.Parse(community[^36..]) }));
    }

    [Fact]
    public async Task Retrying_a_post_does_not_duplicate_it()
    {
        var author = await app.Register(); var community = await author.Community();
        var draft = new { requestKey = Guid.NewGuid(), title = "Una duda", body = "Texto" };
        var ids = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => author.Http.Post<Item>($"{community}/posts", draft)));
        Assert.Single(ids.Distinct());
        Assert.Single((await author.Http.Get<Page<Post>>($"{community}/posts")).Items);
        await author.Http.Rejects(Conflict, "post_request_conflict", Post, $"{community}/posts", draft with { body = "Otro texto" });
    }

    [Fact]
    public async Task Invalid_content_is_rejected_before_reaching_the_database()
    {
        var author = await app.Register(); var community = await author.Community();
        var key = Guid.NewGuid();
        foreach (var draft in new object[]
        {
            new { title = "Sin clave", body = "x" }, new { requestKey = key, body = "sin título" }, new { requestKey = key, title = "ab", body = "x" },
            new { requestKey = key, title = "Vacío", body = "\n \t" }, new { requestKey = key, title = new string('a', 161), body = "x" },
            new { requestKey = key, title = "Etiquetas", body = "x", tagIds = new[] { Guid.NewGuid() } }, new { requestKey = key, title = "Nulo", body = "a\0b" }
        }) await author.Http.Rejects(BadRequest, "invalid_request", Post, $"{community}/posts", draft);
        await author.Http.Rejects(BadRequest, "invalid_request", Get, $"{community}/posts?order=azar");
        await author.Http.Rejects(BadRequest, "invalid_page", Get, $"{community}/posts?limit=51");
        await author.Http.Rejects(BadRequest, "invalid_page", Get, $"{community}/posts?beforeId={key}");
    }

    [Theory]
    [InlineData("recent")]
    [InlineData("score")]
    public async Task Pagination_visits_every_post_once(string order)
    {
        var author = await app.Register(); var voter = await app.Register(); var community = await author.Community(voter);
        var created = new List<Guid>();
        for (var i = 0; i < 7; i++) created.Add(await author.Post(community, $"Duda {i}"));
        foreach (var post in created.Take(3)) await voter.Http.Send(Put, $"{community}/posts/{post}/vote", new { value = 1 });

        var visited = new List<Post>();
        for (string? cursor = ""; cursor is not null;)
        {
            var page = await author.Http.Get<Page<Post>>($"{community}/posts?order={order}&limit=2{cursor}");
            visited.AddRange(page.Items);
            cursor = page.Next is { } next ? $"&beforeTime={next.BeforeTime:O}&beforeId={next.BeforeId}" + (next.BeforeScore is { } score ? $"&beforeScore={score}" : "") : null;
        }
        var newest = Enumerable.Reverse(created);
        Assert.Equal(order == "recent" ? newest : newest.OrderByDescending(id => created.IndexOf(id) < 3), visited.Select(post => post.Id));
    }

    [Fact]
    public async Task Search_is_literal_and_combines_with_tags()
    {
        var author = await app.Register(); var community = await author.Community();
        var tag = (await author.Http.Try(Put, $"{community}/tags", new { name = "Grafos", active = true })).Content;
        var tagId = System.Text.Json.JsonDocument.Parse(await tag.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        await author.Http.Rejects(Conflict, "tag_name_conflict", Put, $"{community}/tags", new { name = "GRAFOS", active = true });
        var tagged = await author.Post(community, "Avance del 100%", "Dijkstra", tagId);
        await author.Post(community, "Avance del 1000", "Otro");

        async Task<IEnumerable<Guid>> Find(string filter) => (await author.Http.Get<Page<Post>>($"{community}/posts?{filter}")).Items.Select(post => post.Id);
        Assert.Equal([tagged], await Find("query=100%25"));
        Assert.Equal([tagged], await Find("query=DIJKSTRA"));
        Assert.Equal([tagged], await Find($"tagId={tagId}"));
        Assert.Empty(await Find($"tagId={tagId}&query=otro"));
        Assert.Equal("Grafos", Assert.Single((await author.Http.Get<Page<Post>>($"{community}/posts?query=dijkstra")).Items[0].Tags).Name);

        await author.Http.Send(Put, $"{community}/posts/{tagged}", new { title = "Editada", body = "Sin etiqueta", tagIds = Array.Empty<Guid>() });
        Assert.Empty(await Find($"tagId={tagId}"));
    }

    [Fact]
    public async Task Votes_count_once_per_person_and_never_for_the_author()
    {
        var author = await app.Register(); var voter = await app.Register(); var community = await author.Community(voter);
        var post = await author.Post(community); var vote = $"{community}/posts/{post}/vote";
        await author.Http.Rejects(NotFound, "unavailable", Put, vote, new { value = 1 });
        await voter.Http.Rejects(BadRequest, "invalid_request", Put, vote, new { value = 5 });
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => voter.Http.Send(Put, vote, new { value = 1 })));
        var seen = Assert.Single((await voter.Http.Get<Page<Post>>($"{community}/posts")).Items);
        Assert.Equal((1, 1), (seen.Score, seen.MyVote));
        await voter.Http.Send(Put, vote, new { value = 0 });
        Assert.Equal(0, Assert.Single((await author.Http.Get<Page<Post>>($"{community}/posts")).Items).Score);
    }

    [Fact]
    public async Task Only_the_author_edits_and_deletion_keeps_the_conversation()
    {
        var author = await app.Register(); var peer = await app.Register(); var community = await author.Community(peer);
        var post = await author.Post(community);
        var comment = await peer.Http.Post<Comment>($"{community}/posts/{post}/comments", new { body = "Respuesta" });
        await author.Http.Rejects(NotFound, "unavailable", Put, $"{community}/comments/{comment.Id}", new { body = "Ajena" });
        await peer.Http.Rejects(NotFound, "unavailable", Put, $"{community}/posts/{post}", new { title = "Ajeno", body = "x" });
        await peer.Http.Rejects(NotFound, "unavailable", Delete, $"{community}/posts/{post}");
        await peer.Http.Send(Put, $"{community}/comments/{comment.Id}", new { body = "Corregida" });

        await author.Http.Send(Delete, $"{community}/posts/{post}");
        var tombstone = Assert.Single((await peer.Http.Get<Page<Post>>($"{community}/posts")).Items);
        Assert.Equal(("DELETED", null), (tombstone.Status, tombstone.Body));
        Assert.Equal("Corregida", Assert.Single(await peer.Http.Get<List<Comment>>($"{community}/posts/{post}/comments")).Body);
        await peer.Http.Rejects(NotFound, "unavailable", Post, $"{community}/posts/{post}/comments", new { body = "Tarde" });
        Assert.Null(await app.Sql<string>("select body from replica.community_post where id = @post", new { post }));
    }

    [Fact]
    public async Task Moderation_is_private_and_two_moderators_cannot_resolve_the_same_report()
    {
        var admin = await app.Register(); var moderator = await app.Register(); var author = await app.Register(); var reporter = await app.Register();
        var community = await admin.Community(moderator, author, reporter);
        await admin.Http.Send(Put, $"{community}/members", new { accountId = moderator.Id, role = "MODERATOR", state = "ACTIVE" });
        var post = await author.Post(community, "Publicidad");
        var report = await reporter.Http.Post<Item>($"{community}/reports", new { postId = post, reason = "Es publicidad" });
        await reporter.Http.Rejects(Conflict, "report_already_open", Post, $"{community}/reports", new { postId = post, reason = "Otra vez" });
        await author.Http.Rejects(NotFound, "unavailable", Get, $"{community}/reports");
        await moderator.Http.Rejects(NotFound, "unavailable", Get, $"{community}/administration");

        var resolution = $"{community}/reports/{report.Id}/resolution";
        var results = await Task.WhenAll(
            admin.Http.Try(Post, resolution, new { decision = "RESOLVED", note = "Oculto por publicidad", hide = true }),
            moderator.Http.Try(Post, resolution, new { decision = "DISMISSED", note = "No es para tanto", hide = false }));
        Assert.Equal([HttpStatusCode.NoContent, Conflict], results.Select(result => result.StatusCode).Order());
        Assert.Empty((await admin.Http.Get<Page<Report>>($"{community}/reports")).Items);
        Assert.Equal(1, await app.Sql<int>("select count(*) from replica.community_moderation_event where report_id = @Id and action in ('RESOLVE_REPORT', 'DISMISS_REPORT')", report));
    }

    [Fact]
    public async Task Suspension_takes_effect_in_open_sessions()
    {
        var admin = await app.Register(); var member = await app.Register(); var community = await admin.Community(member);
        await member.Post(community);
        await admin.Http.Send(Put, $"{community}/members", new { accountId = member.Id, role = "MEMBER", state = "SUSPENDED" });
        await member.Http.Rejects(NotFound, "unavailable", Get, $"{community}/posts");
    }

    [Fact]
    public async Task Daily_report_counts_visible_contributions_and_ranks_by_votes()
    {
        var author = await app.Register("Autora"); var voters = await Task.WhenAll(Enumerable.Range(0, 3).Select(i => app.Register($"Votante {i}")));
        var community = await author.Community(voters);
        var post = await author.Post(community); var deleted = await author.Post(community);
        await voters[0].Http.Post<Comment>($"{community}/posts/{post}/comments", new { body = "Aporte" });
        await author.Http.Send(Delete, $"{community}/posts/{deleted}");
        foreach (var voter in voters) await voter.Http.Send(Put, $"{community}/posts/{post}/vote", new { value = 1 });

        var report = await author.Http.Get<DailyReport>($"{community}/report");
        Assert.Equal((2, 5, 4), (report.Produced, report.Quota, report.Staff));
        Assert.Equal((1, author.Id, 3, 2), (report.Ranking[0].Place, report.Ranking[0].AccountId, report.Ranking[0].Energy, report.Ranking[0].Level));
    }

    /// <summary>Medianoche en UTC es media tarde en Managua: la cuota no debe reiniciarse entonces.</summary>
    [Fact]
    public async Task The_day_starts_at_local_midnight() =>
        Assert.Equal("America/Managua", await app.Service<Database>().Single<string>("select current_setting('TimeZone')", new { }, default));

    [Fact]
    public async Task Concurrent_edits_are_detected_instead_of_overwritten()
    {
        var owner = await app.Register(); var community = await owner.Community();
        var settings = (await owner.Http.Get<Administration>($"{community}/administration")).Community;
        var edit = new { name = "Nombre nuevo", description = "", rules = "Respeto", open = false, version = settings.Version };
        await owner.Http.Send(Put, community, edit);
        await owner.Http.Rejects(Conflict, "stale_community", Put, community, edit with { name = "Pisado" });
        var saved = (await owner.Http.Get<Administration>($"{community}/administration")).Community;
        Assert.Equal(("Nombre nuevo", false), (saved.Name, saved.Open));

        var profile = await owner.Http.Get<Profile>("/api/me/profile");
        var change = new { alias = "Alias nuevo", description = "", version = profile.Version };
        await owner.Http.Send(Put, "/api/me/profile", change);
        await owner.Http.Rejects(Conflict, "stale_profile", Put, "/api/me/profile", change);

        // Un valor anterior a la lista se conserva, pero no se puede escribir uno nuevo que no esté en ella.
        await app.Sql<object>("update replica.account_profile set declared_university = 'Escrita a mano' where account_id = @id", new { id = owner.Id });
        object Edit(string university, string career) => new { alias = "Alias nuevo", description = "", declaredUniversity = university, declaredCareer = career, version = profile.Version + 1 };
        await owner.Http.Rejects(BadRequest, "invalid_request", Put, "/api/me/profile", Edit("Otra escrita a mano", "Derecho"));
        await owner.Http.Rejects(BadRequest, "invalid_request", Put, "/api/me/profile", Edit("Escrita a mano", "Inventada"));
        await owner.Http.Send(Put, "/api/me/profile", Edit("Escrita a mano", "Derecho"));
    }

    [Fact]
    public async Task Profile_shows_only_activity_from_shared_communities()
    {
        var author = await app.Register("Autora"); var viewer = await app.Register();
        var shared = await author.Community(viewer); var secret = await author.Community();
        var visible = await author.Post(shared); await author.Post(secret, "Privada");
        Assert.Equal("Autora", (await viewer.Http.Get<Profile>($"/api/profiles/{author.Id}")).Alias);
        Assert.Equal(visible, Assert.Single((await viewer.Http.Get<Page<Activity>>($"/api/profiles/{author.Id}/activity")).Items).PostId);
        await author.Http.Rejects(BadRequest, "invalid_request", Put, "/api/me/avatar", new { avatar = "9-9-9" });
        await author.Http.Send(Put, "/api/me/avatar", new { avatar = "1-2-3-4-0-1" });
        Assert.Equal("1-2-3-4-0-1", (await viewer.Http.Get<Page<Post>>($"{shared}/posts")).Items[0].AuthorAvatar);
    }
}
