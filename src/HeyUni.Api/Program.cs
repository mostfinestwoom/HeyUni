using HeyUni.Api;
using HeyUni.Api.Endpoints;
using HeyUni.Api.Security;
using HeyUni.Application;
using HeyUni.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;
using Scalar.AspNetCore;

// Tareas administrativas: dotnet run -- provision migrate seed. No levantan el servidor web.
string[] tasks = [.. args.TakeWhile(argument => argument is "provision" or "migrate" or "seed")];
var builder = WebApplication.CreateBuilder(args[tasks.Length..]);
string Connection(string name) => builder.Configuration.GetConnectionString(name) is { Length: > 0 } value
    ? value : throw new InvalidOperationException($"Falta la cadena de conexión ConnectionStrings:{name}.");

if (tasks.Length > 0)
{
    foreach (var task in tasks)
    {
        await (task switch
        {
            "provision" => DatabaseSetup.Provision(Connection("Admin"), Connection("Migrator"), Connection("Runtime")),
            "migrate" => DatabaseSetup.Migrate(Connection("Migrator"), Connection("Runtime")),
            _ => DatabaseSetup.Seed(Connection("Migrator"))
        });
        Console.WriteLine($"Completado: {task}");
    }
    return;
}

builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 128 * 1024);
builder.Services.AddInfrastructure(Connection("Runtime"), builder.Configuration["TimeZone"] ?? "America/Managua");
builder.Services.AddExceptionHandler<Errors>().AddProblemDetails();
builder.Services.AddSingleton<RateLimits>().AddRateLimiter(options => RateLimits.Configure(options, builder.Configuration));
builder.Services.AddAuthentication(SessionAuthentication.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.SchemeName, null);
// Todo exige sesión salvo lo marcado como público: olvidar una anotación deja el endpoint cerrado, no abierto.
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "HeyUni";
    document.Info.Description = "Comunidades académicas entre universidades. Los errores usan application/problem+json con un campo code estable.";
    return Task.CompletedTask;
}));
// Detrás de un proxy, la IP real llega en una cabecera. Solo se lee si se declara cuántos proxies propios hay delante:
// de lo contrario, cualquiera podría inventarse una IP y esquivar los límites.
var proxies = builder.Configuration.GetValue("Proxies", 0);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = proxies;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();
await app.Services.GetRequiredService<RuntimeIdentityGuard>().Verify();

if (proxies > 0) app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseDefaultFiles();
// no-cache no impide guardar el archivo: obliga a preguntar si cambió, para no mezclar versiones tras un despliegue.
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache" });
app.UseCrossOriginGuard();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", async (NpgsqlDataSource source, CancellationToken ct) =>
{
    await using var command = source.CreateCommand("select 1");
    await command.ExecuteScalarAsync(ct);
    return Results.Ok();
}).AllowAnonymous().ExcludeFromDescription();
app.MapOpenApi().AllowAnonymous();
app.MapScalarApiReference("/docs", options => options.WithTitle("API de HeyUni")
    // Sin herramientas del proveedor: abren publicidad propia y envían datos de uso.
    .HideDeveloperTools().DisableAgent().DisableMcp().DisableTelemetry().HideClientButton().DisableDefaultFonts()).AllowAnonymous();
var api = app.MapGroup("/api").ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized);
api.MapAccounts(builder.Configuration["DemoLogin"] is { Length: > 0 } demo ? demo : null);
api.MapCommunities();
api.MapAcademics();
app.Run();

public partial class Program;
