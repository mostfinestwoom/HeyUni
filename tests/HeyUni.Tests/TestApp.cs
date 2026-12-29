using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using HeyUni.Application;
using HeyUni.Infrastructure;
using HeyUni.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(TestApp))]

namespace HeyUni.Tests;

/// <summary>
/// La API completa sobre un PostgreSQL real y vacío. Usa el servidor de HEYUNI_TEST_ADMIN o, si no existe, un contenedor.
/// Nunca se omiten pruebas en silencio: sin base de datos, fallan.
/// </summary>
public sealed class TestApp : IAsyncLifetime
{
    private PostgreSqlContainer? container;
    private WebApplicationFactory<Program> factory = null!;
    private string superuser = null!;

    public string Migrator { get; private set; } = null!;
    public string Runtime { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        superuser = Environment.GetEnvironmentVariable("HEYUNI_TEST_ADMIN") ?? await StartContainer();
        await using (var connection = new NpgsqlConnection(superuser))
        {
            // El dueño no es superusuario, igual que en los servicios administrados como Neon.
            await connection.ExecuteAsync("create role test_owner login createrole password 'owner'");
            await connection.ExecuteAsync("create database heyuni_test owner test_owner");
        }
        superuser = With(superuser, null, null);
        Migrator = With(superuser, "test_migrator", "it's a \"secret\"");
        Runtime = With(superuser, "test_runtime", "runtime");
        await DatabaseSetup.Provision(With(superuser, "test_owner", "owner"), Migrator, Runtime);
        await DatabaseSetup.Migrate(Migrator, Runtime);
        await DatabaseSetup.Seed(Migrator);
        factory = Host();
    }

    /// <summary>Entorno de producción, para probar las cookies seguras reales. Los límites altos evitan interferencias entre pruebas.</summary>
    public WebApplicationFactory<Program> Host(int credentialsPerMinute = 100_000, int loginPer5Minutes = 100_000, int proxies = 0) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:Runtime", Runtime)
            .UseSetting("Logging:LogLevel:Default", "Warning")
            .UseSetting("DemoLogin", "demo.alba")
            .UseSetting("Proxies", proxies.ToString())
            .UseSetting("RateLimits:ApiPerMinute", "1000000")
            .UseSetting("RateLimits:CredentialsPerMinute", credentialsPerMinute.ToString())
            .UseSetting("RateLimits:LoginPer5Minutes", loginPer5Minutes.ToString()));

    public T Service<T>() where T : notnull => (T)factory.Services.GetService(typeof(T))!;

    public HttpClient Browser(WebApplicationFactory<Program>? host = null, bool cookies = true) =>
        (host ?? factory).CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false, HandleCookies = cookies });

    public async Task<User> Register(string alias = "Persona de prueba")
    {
        var studentCard = NewCard();
        var browser = Browser();
        var created = await browser.Post<Registered>("/api/auth/register", new { university = "uam", studentCard, password = User.Password, alias });
        var user = new User(browser, created.AccountId, $"{studentCard}@uam", created.RecoveryCode);
        await user.SignIn(browser);
        return user;
    }

    public static string NewCard() => Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999).ToString();

    public async Task<HttpClient> Demo()
    {
        var browser = Browser();
        (await browser.PostAsJsonAsync("/api/auth/demo", new { })).EnsureSuccessStatusCode();
        return browser;
    }

    /// <summary>Consulta como superusuario, para comprobar lo que quedó guardado.</summary>
    public async Task<T> Sql<T>(string sql, object? args = null)
    {
        await using var connection = new NpgsqlConnection(superuser);
        return (await connection.ExecuteScalarAsync<T>(sql, args))!;
    }

    private async Task<string> StartContainer()
    {
        container = new PostgreSqlBuilder("postgres:18").Build();
        await container.StartAsync();
        return container.GetConnectionString();
    }

    private static string With(string connection, string? user, string? password)
    {
        var builder = new NpgsqlConnectionStringBuilder(connection) { Database = "heyuni_test" };
        if (user is not null) (builder.Username, builder.Password) = (user, password);
        return builder.ConnectionString;
    }

    public async ValueTask DisposeAsync()
    {
        await factory.DisposeAsync();
        if (container is not null) await container.DisposeAsync();
    }
}

public sealed record User(HttpClient Http, Guid Id, string Login, string RecoveryCode)
{
    public const string Password = "contraseña larga 1";

    public async Task SignIn(HttpClient browser, string password = Password) =>
        (await browser.PostAsJsonAsync("/api/auth/login", new { login = Login, password })).EnsureSuccessStatusCode();

    /// <summary>Crea una comunidad abierta y mete en ella a los demás.</summary>
    public async Task<string> Community(params User[] members)
    {
        var community = await Http.Post<Item>("/api/communities", new { name = "Comunidad de prueba", rules = "Respeto", open = true });
        foreach (var member in members) await member.Http.Send(HttpMethod.Put, $"/api/communities/{community.Id}/membership");
        return $"/api/communities/{community.Id}";
    }

    public async Task<Guid> Post(string community, string title = "Una duda", string body = "Contenido", params Guid[] tagIds) =>
        (await Http.Post<Item>($"{community}/posts", new { requestKey = Guid.NewGuid(), title, body, tagIds })).Id;
}

public sealed record Item(Guid Id);

public static class HttpExtensions
{
    public static async Task<T> Get<T>(this HttpClient http, string path)
    {
        var response = await http.GetAsync(path);
        Assert.True(response.IsSuccessStatusCode, $"GET {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<T> Post<T>(this HttpClient http, string path, object body)
    {
        var response = await http.PostAsJsonAsync(path, body);
        Assert.True(response.IsSuccessStatusCode, $"POST {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task Send(this HttpClient http, HttpMethod method, string path, object? body = null)
    {
        var response = await http.Try(method, path, body);
        Assert.True(response.IsSuccessStatusCode, $"{method} {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    public static Task<HttpResponseMessage> Try(this HttpClient http, HttpMethod method, string path, object? body = null) =>
        http.SendAsync(new(method, path) { Content = body is null ? null : JsonContent.Create(body) });

    public static async Task Rejects(this HttpClient http, HttpStatusCode status, string code, HttpMethod method, string path, object? body = null)
    {
        var response = await http.Try(method, path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"{method} {path}: se esperaba {(int)status}, llegó {(int)response.StatusCode} {text}");
        Assert.Equal(code, JsonDocument.Parse(text).RootElement.GetProperty("code").GetString());
    }
}
