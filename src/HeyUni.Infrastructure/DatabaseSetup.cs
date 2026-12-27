using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;
using DbUp;
using DbUp.Engine;
using Npgsql;

namespace HeyUni.Infrastructure;

/// <summary>Tareas administrativas. Se ejecutan aparte, con otras credenciales; el proceso web nunca las recibe.</summary>
public static partial class DatabaseSetup
{
    [GeneratedRegex(@"\A[a-z_][a-z0-9_]*\z")]
    private static partial Regex SimpleName { get; }

    [GeneratedRegex(@"\AV(\d+)__\w+\.sql\z")]
    private static partial Regex MigrationName { get; }

    /// <summary>Crea los roles que falten, sin tocar los existentes. El usuario y la contraseña salen de cada cadena de conexión.</summary>
    public static async Task Provision(string admin, string migrator, string runtime)
    {
        var (owner, web) = Identities(migrator, runtime);
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        const string limits = "nosuperuser nocreatedb nocreaterole nobypassrls";
        await CreateRole(connection, "replica_app", $"nologin {limits}");
        await CreateRole(connection, "replica_academic", $"nologin {limits}");
        await CreateRole(connection, owner.Username!, $"login {limits}", owner.Password);
        await CreateRole(connection, web.Username!, $"login {limits} in role replica_app", web.Password);
        await connection.ExecuteAsync(await connection.QuerySingleAsync<string>(
            "select format('grant create on database %I to %I', current_database(), @user)", new { user = owner.Username }));
    }

    private static async Task CreateRole(NpgsqlConnection connection, string name, string options, string? password = null)
    {
        if (await connection.QuerySingleAsync<bool>("select exists(select 1 from pg_roles where rolname = @name)", new { name })) return;
        // CREATE ROLE no admite parámetros: format() con %I y %L escapa el nombre y la contraseña en el servidor.
        await connection.ExecuteAsync(await connection.QuerySingleAsync<string>(
            $"select format('create role %I {options}', @name::text) || coalesce(format(' password %L', @password::text), '')",
            new { name, password }));
    }

    public static async Task Migrate(string migrator, string runtime)
    {
        var (_, web) = Identities(migrator, runtime);
        await using (var connection = new NpgsqlConnection(migrator))
        {
            await connection.ExecuteAsync("create schema if not exists replica_meta");
        }
        var result = DeployChanges.To.PostgresqlDatabase(migrator)
            .WithScripts(Migrations().Select(file => new SqlScript(file.Name,
                file.Sql.Replace("${backendLogin}", web.Username), new SqlScriptOptions { RunGroupOrder = file.Version })))
            .WithVariablesDisabled()
            .WithTransactionPerScript()
            .JournalToPostgresqlTable("replica_meta", "schema_versions")
            .LogToConsole()
            .Build().PerformUpgrade();
        if (!result.Successful) throw new InvalidOperationException($"La migración {result.ErrorScript?.Name} falló.", result.Error);
    }

    /// <summary>Carga personas y universidades ficticias una sola vez.</summary>
    public static async Task Seed(string migrator)
    {
        await using var connection = new NpgsqlConnection(migrator);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        if (!await connection.QuerySingleAsync<bool>("select exists(select 1 from replica.access_account where login_identifier = 'demo.alba')"))
        {
            await connection.ExecuteAsync(Resource("demo.sql"));
            // Nadie conoce estas contraseñas: a la cuenta de demostración solo se entra por su botón.
            await connection.ExecuteAsync("update replica.access_account set password_hash = @hash where login_identifier like 'demo.%'",
                new { hash = new PasswordVault().Hash(HeyUni.Application.Secret.SessionToken().Text) });
        }
        await transaction.CommitAsync();
    }

    public static IEnumerable<(int Version, string Name, string Sql)> Migrations() =>
        from name in Assembly.GetExecutingAssembly().GetManifestResourceNames()
        let match = MigrationName.Match(name)
        where match.Success
        let version = int.Parse(match.Groups[1].ValueSpan)
        orderby version
        select (version, name, Resource(name));

    private static string Resource(string name)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    private static (NpgsqlConnectionStringBuilder Owner, NpgsqlConnectionStringBuilder Web) Identities(string migrator, string runtime)
    {
        NpgsqlConnectionStringBuilder owner = new(migrator), web = new(runtime);
        // El nombre del usuario web se inserta en las migraciones: solo se acepta un identificador simple.
        if (owner.Username is null || web.Username is null || !SimpleName.IsMatch(owner.Username) || !SimpleName.IsMatch(web.Username))
            throw new InvalidOperationException("Los usuarios de base de datos deben ser identificadores simples en minúsculas.");
        if (owner.Username == web.Username)
            throw new InvalidOperationException("El usuario de migraciones y el del servidor web deben ser distintos.");
        return (owner, web);
    }
}
