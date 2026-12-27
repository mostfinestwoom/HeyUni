using System.Text.Json;
using Dapper;
using HeyUni.Domain;
using Npgsql;

namespace HeyUni.Infrastructure;

/// <summary>Único punto que habla con PostgreSQL y que traduce sus errores a fallos de la aplicación.</summary>
public sealed class Database(NpgsqlDataSource source)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    static Database() => DefaultTypeMap.MatchNamesWithUnderscores = true;

    public Task<List<T>> List<T>(string sql, object args, CancellationToken ct) =>
        Run(async connection => (await connection.QueryAsync<T>(new CommandDefinition(sql, args, cancellationToken: ct))).AsList(), ct);

    public Task<T> Single<T>(string sql, object args, CancellationToken ct) =>
        Run(connection => connection.QuerySingleAsync<T>(new CommandDefinition(sql, args, cancellationToken: ct)), ct);

    public Task<T?> Find<T>(string sql, object args, CancellationToken ct) =>
        Run(connection => connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, args, cancellationToken: ct)), ct);

    public Task Execute(string sql, object args, CancellationToken ct) =>
        Run(connection => connection.ExecuteAsync(new CommandDefinition(sql, args, cancellationToken: ct)), ct);

    /// <summary>Para las funciones que devuelven jsonb ya compuesto.</summary>
    public async Task<T?> Document<T>(string sql, object args, CancellationToken ct) =>
        await Single<string?>(sql, args, ct) is { } json ? JsonSerializer.Deserialize<T>(json, Json) : default;

    /// <summary>Varias operaciones que se confirman juntas.</summary>
    public Task<T> Transaction<T>(Func<NpgsqlConnection, Task<T>> work, CancellationToken ct) => Run(async connection =>
    {
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var result = await work(connection);
        await transaction.CommitAsync(ct);
        return result;
    }, ct);

    private async Task<T> Run<T>(Func<NpgsqlConnection, Task<T>> work, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        try
        {
            return await work(connection);
        }
        catch (PostgresException error) when (Translate(error) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>Los códigos P1xxx los lanzan las funciones propias, con un identificador seguro como mensaje.</summary>
    private static HeyUniException? Translate(PostgresException error) => error.SqlState switch
    {
        "P1401" => new(FailureKind.Unauthenticated, "session_required"),
        "P1002" or "P1004" or "P1404" => new(FailureKind.Unavailable, "unavailable"),
        "P1003" or "P1005" or "P1006" or "P1007" or "P1409" => new(FailureKind.Conflict, error.MessageText),
        PostgresErrorCodes.UniqueViolation when error.ConstraintName == "access_account_login_identifier_key"
            => new(FailureKind.Conflict, "login_unavailable"),
        PostgresErrorCodes.InvalidParameterValue or PostgresErrorCodes.CheckViolation or PostgresErrorCodes.NotNullViolation
            => HeyUniException.Invalid("invalid_request"),
        _ => null
    };
}
