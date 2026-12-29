using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using HeyUni.Application;
using HeyUni.Infrastructure;
using Npgsql;

namespace HeyUni.Tests;

public class SecurityTests(TestApp app)
{
    private static readonly HttpMethod Put = HttpMethod.Put, Post = HttpMethod.Post;

    [Fact]
    public async Task Web_user_has_no_write_permission_on_any_table()
    {
        var writable = await app.Sql<string>("""
            select string_agg(c.oid::regclass || ' ' || p.privilege, ', ')
            from pg_class c join pg_namespace n on n.oid = c.relnamespace,
                 unnest(array['INSERT','UPDATE','DELETE','TRUNCATE']) p(privilege)
            where n.nspname in ('replica', 'replica_meta') and c.relkind in ('r', 'p', 'v')
              and has_table_privilege('test_runtime', c.oid, p.privilege)
            """);
        Assert.Null(writable);

        await using var connection = new NpgsqlConnection(app.Runtime);
        foreach (var sql in new[]
        {
            "insert into replica.community(slug, name, description, rules) values ('abc', 'abc', '', 'abc')",
            "update replica.community_membership set role = 'ADMIN'",
            "delete from replica.community_post",
            "select password_hash from replica.access_account",
            "select token_hash from replica.account_session",
            "select replica.award_merit(null, null, null, null, null)",
            // Reemplazadas en V13: cambiaban la contraseña sin cerrar sesiones.
            "select replica.change_password(null, null, null)",
            "select replica.register_account(null, null, null, null, null)"
        })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => connection.ExecuteAsync(sql));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }
    }

    [Fact]
    public async Task Server_refuses_to_start_with_the_schema_owner()
    {
        await using var owner = NpgsqlDataSource.Create(app.Migrator);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new RuntimeIdentityGuard(owner).Verify());
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseSetup.Migrate(app.Migrator, app.Migrator));
    }

    /// <summary>Recorre el contrato publicado, así que un endpoint nuevo queda cubierto sin escribir otra prueba.</summary>
    [Fact]
    public async Task Every_endpoint_requires_a_session_except_the_public_ones()
    {
        var browser = app.Browser(cookies: false);
        var paths = (await browser.Get<JsonElement>("/openapi/v1.json")).GetProperty("paths").EnumerateObject().ToList();
        var open = new List<string>();
        foreach (var path in paths)
            foreach (var operation in path.Value.EnumerateObject())
            {
                var response = await browser.Try(new(operation.Name.ToUpperInvariant()),
                    System.Text.RegularExpressions.Regex.Replace(path.Name, "{.*?}", Guid.NewGuid().ToString()), operation.Name == "get" ? null : new { });
                if (response.StatusCode != HttpStatusCode.Unauthorized || path.Name == "/api/auth/login" || path.Name == "/api/auth/token") open.Add(path.Name);
            }
        Assert.True(paths.Count > 30);
        Assert.Equal(["/api/auth/demo", "/api/auth/login", "/api/auth/logout", "/api/auth/options", "/api/auth/recover", "/api/auth/register", "/api/auth/token"],
            open.Order());
    }

    [Fact]
    public async Task Session_cookie_is_protected_and_only_its_hash_is_stored()
    {
        var user = await app.Register();
        var response = await app.Browser().PostAsJsonAsync("/api/auth/login", new { login = user.Login.ToUpperInvariant(), password = User.Password });
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("__Host-heyuni=", cookie);
        foreach (var flag in new[] { "secure", "httponly", "samesite=strict", "path=/" }) Assert.Contains(flag, cookie);
        var token = cookie["__Host-heyuni=".Length..cookie.IndexOf(';')];
        Assert.Equal(1, await app.Sql<int>("select count(*) from replica.account_session where token_hash = @hash", new { hash = Secret.HashOf(token) }));
        Assert.DoesNotContain(token, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Password_change_closes_other_sessions_and_keeps_the_current_one()
    {
        var user = await app.Register();
        var other = app.Browser();
        await user.SignIn(other);
        await user.Http.Rejects(HttpStatusCode.BadRequest, "wrong_password", Put, "/api/me/password", new { current = "no es la correcta", replacement = "otra contraseña 2" });
        await user.Http.Rejects(HttpStatusCode.BadRequest, "invalid_password", Put, "/api/me/password", new { current = User.Password, replacement = "corta" });
        await other.Send(HttpMethod.Get, "/api/me");

        await user.Http.Send(Put, "/api/me/password", new { current = User.Password, replacement = "otra contraseña 2" });

        await user.Http.Send(HttpMethod.Get, "/api/me");
        await other.Rejects(HttpStatusCode.Unauthorized, "session_required", HttpMethod.Get, "/api/me");
        await app.Browser().Rejects(HttpStatusCode.Unauthorized, "invalid_credentials", Post, "/api/auth/login", new { login = user.Login, password = User.Password });
        await user.SignIn(app.Browser(), "otra contraseña 2");
    }

    [Fact]
    public async Task Session_cannot_open_with_a_password_replaced_meanwhile()
    {
        var user = await app.Register();
        var accounts = app.Service<IAccountStore>();
        var verified = (await accounts.Find(user.Login, default))!.PasswordHash;
        await user.Http.Send(Put, "/api/me/password", new { current = User.Password, replacement = "otra contraseña 2" });
        Assert.False(await accounts.OpenSession(user.Id, verified, Secret.SessionToken().Hash, default));
    }

    [Fact]
    public async Task Recovery_code_works_once_and_closes_every_session()
    {
        var user = await app.Register();
        var request = new { login = user.Login, code = user.RecoveryCode.ToLowerInvariant(), replacement = "recuperada 12345" };
        await app.Browser().Rejects(HttpStatusCode.BadRequest, "invalid_recovery", Post, "/api/auth/recover", new { login = user.Login, code = "AAAA", request.replacement });
        var next = await app.Browser().Post<RecoveryCode>("/api/auth/recover", request);
        Assert.NotEqual(user.RecoveryCode, next.Code);
        await user.Http.Rejects(HttpStatusCode.Unauthorized, "session_required", HttpMethod.Get, "/api/me");
        await app.Browser().Rejects(HttpStatusCode.BadRequest, "invalid_recovery", Post, "/api/auth/recover", request);
        await user.SignIn(app.Browser(), "recuperada 12345");
    }

    [Fact]
    public async Task Logout_invalidates_the_session_on_the_server()
    {
        var user = await app.Register();
        var token = (await app.Browser().Post<JsonElement>("/api/auth/token", new { login = user.Login, password = User.Password })).GetProperty("token").GetString();
        var mobile = app.Browser();
        mobile.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(user.Id, (await mobile.Get<JsonElement>("/api/me")).GetProperty("accountId").GetGuid());
        await mobile.Send(Post, "/api/auth/logout");
        await mobile.Rejects(HttpStatusCode.Unauthorized, "session_required", HttpMethod.Get, "/api/me");
        await user.Http.Send(HttpMethod.Get, "/api/me");
    }

    [Theory]
    [InlineData("created_at = now() - interval '14 days 1 minute'")]
    [InlineData("last_seen_at = now() - interval '24 hours 1 minute'")]
    public async Task Sessions_expire(string change)
    {
        var user = await app.Register();
        await app.Sql<object>($"update replica.account_session set {change} where account_id = @Id", new { user.Id });
        await user.Http.Rejects(HttpStatusCode.Unauthorized, "session_required", HttpMethod.Get, "/api/me");
    }

    [Fact]
    public async Task Disabled_account_loses_its_open_sessions()
    {
        var user = await app.Register();
        await app.Sql<object>("update replica.access_account set enabled = false where id = @Id", new { user.Id });
        await user.Http.Rejects(HttpStatusCode.Unauthorized, "session_required", HttpMethod.Get, "/api/me");
        await app.Browser().Rejects(HttpStatusCode.Unauthorized, "invalid_credentials", Post, "/api/auth/login", new { login = user.Login, password = User.Password });
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site", false)]
    [InlineData("Sec-Fetch-Site", "same-site", false)]
    [InlineData("Sec-Fetch-Site", "same-origin", true)]
    [InlineData("Origin", "https://atacante.example", false)]
    [InlineData("Origin", "null", false)]
    [InlineData("Origin", "https://localhost", true)]
    public async Task Requests_from_other_sites_cannot_change_data(string header, string value, bool allowed)
    {
        var user = await app.Register();
        user.Http.DefaultRequestHeaders.Add(header, value);
        var draft = new { name = "Comunidad", rules = "Respeto", open = true };
        if (allowed) await user.Http.Send(Post, "/api/communities", draft);
        else await user.Http.Rejects(HttpStatusCode.Forbidden, "cross_origin_rejected", Post, "/api/communities", draft);
    }

    [Fact]
    public async Task Attempts_are_limited_by_address_and_by_account()
    {
        await using var byAddress = app.Host(credentialsPerMinute: 3);
        var browser = app.Browser(byAddress);
        for (var i = 0; i < 3; i++) await browser.Rejects(HttpStatusCode.Unauthorized, "invalid_credentials", Post, "/api/auth/login", new { login = $"nadie{i}", password = User.Password });
        await browser.Rejects(HttpStatusCode.TooManyRequests, "too_many_attempts", Post, "/api/auth/login", new { login = "otro", password = User.Password });

        await using var byAccount = app.Host(loginPer5Minutes: 2);
        browser = app.Browser(byAccount);
        for (var i = 0; i < 2; i++) await browser.Rejects(HttpStatusCode.Unauthorized, "invalid_credentials", Post, "/api/auth/login", new { login = "victima", password = User.Password });
        await browser.Rejects(HttpStatusCode.TooManyRequests, "too_many_attempts", Post, "/api/auth/login", new { login = " VICTIMA ", password = User.Password });
        await browser.Rejects(HttpStatusCode.Unauthorized, "invalid_credentials", Post, "/api/auth/login", new { login = "otra.cuenta", password = User.Password });
    }

    /// <summary>Cadena de Render: visitante, Cloudflare y proxy interno, cuyas direcciones cambian entre peticiones.</summary>
    [Fact]
    public async Task Address_limit_follows_the_visitor_behind_changing_proxies()
    {
        await using var host = app.Host(credentialsPerMinute: 2, proxies: 3);
        async Task<HttpStatusCode> Attempt(string visitor, int hop, string invented = "")
        {
            using var browser = app.Browser(host);
            browser.DefaultRequestHeaders.Add("X-Forwarded-For", $"{invented}{visitor}, 172.70.0.{hop}, 10.0.0.{hop}");
            return (await browser.Try(Post, "/api/auth/login", new { login = $"nadie{hop}", password = User.Password })).StatusCode;
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await Attempt("198.51.100.1", 1));
        Assert.Equal(HttpStatusCode.Unauthorized, await Attempt("198.51.100.1", 2));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Attempt("198.51.100.1", 3));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Attempt("198.51.100.1", 4, invented: "203.0.113.9, "));
        Assert.Equal(HttpStatusCode.Unauthorized, await Attempt("198.51.100.2", 5));
    }

    [Fact]
    public async Task Registration_validates_and_never_accepts_an_academic_identity()
    {
        var browser = app.Browser();
        var studentCard = TestApp.NewCard();
        Task Refuses(string code, object body) => browser.Rejects(HttpStatusCode.BadRequest, code, Post, "/api/auth/register", body);
        await Refuses("invalid_password", new { university = "uam", studentCard, password = "corta", alias = "Ana" });
        await Refuses("invalid_alias", new { university = "uam", studentCard, password = User.Password });
        await Refuses("invalid_card", new { university = "uam", studentCard = "ana.perez", password = User.Password, alias = "Ana" });
        await Refuses("invalid_university", new { university = "inventada", studentCard, password = User.Password, alias = "Ana" });
        await Refuses("invalid_request", new { university = "uam", studentCard, password = User.Password, alias = "Ana", career = "Inventada" });
        await browser.Post<Registered>("/api/auth/register", new { university = "uam", studentCard, password = User.Password, alias = "Ana",
            career = "Derecho", studentId = Guid.NewGuid(), universityId = Guid.NewGuid() });
        await browser.Rejects(HttpStatusCode.Conflict, "login_unavailable", Post, "/api/auth/register",
            new { university = "uam", studentCard = studentCard.Insert(4, "-"), password = User.Password, alias = "Ana" });
        // El mismo número en otra universidad es otra persona.
        await browser.Post<Registered>("/api/auth/register", new { university = "uni", studentCard, password = User.Password, alias = "Ana" });
        Assert.Equal(1, await app.Sql<int>("select count(*) from replica.access_account where login_identifier = @login and student_id is null", new { login = $"{studentCard}@uam" }));
    }

    [Fact]
    public async Task Card_signs_in_and_never_leaves_the_server()
    {
        var user = await app.Register(); var card = user.Login.Split('@')[0];
        var browser = app.Browser();
        await browser.Rejects(HttpStatusCode.Unauthorized, "invalid_credentials", Post, "/api/auth/login", new { university = "uni", studentCard = card, password = User.Password });
        await browser.Send(Post, "/api/auth/login", new { university = "uam", studentCard = $" {card} ", password = User.Password });
        var community = await user.Community(); await user.Post(community);
        foreach (var path in new[] { "/api/me", "/api/me/profile", $"/api/profiles/{user.Id}", $"{community}/administration", $"{community}/posts", $"{community}/report" })
            Assert.DoesNotContain(card, await browser.GetStringAsync(path));
    }

    [Fact]
    public async Task Pages_and_errors_carry_security_headers()
    {
        var browser = app.Browser();
        foreach (var path in new[] { "/", "/api/me", "/api/communities/no-existe" })
        {
            var headers = (await browser.GetAsync(path)).Headers;
            Assert.Contains("script-src 'self';", Assert.Single(headers.GetValues("Content-Security-Policy")));
            Assert.Equal("nosniff", Assert.Single(headers.GetValues("X-Content-Type-Options")));
        }
        var user = await app.Register();
        var failure = await user.Http.PostAsync("/api/communities", new StringContent("{", new MediaTypeHeaderValue("application/json")));
        Assert.Equal(HttpStatusCode.BadRequest, failure.StatusCode);
        Assert.NotEmpty(failure.Headers.GetValues("Content-Security-Policy"));
    }
}
