using Dapper;
using Npgsql;

namespace HeyUni.Infrastructure;

/// <summary>Impide que el servidor web arranque con un usuario administrador o dueño del esquema.</summary>
public sealed class RuntimeIdentityGuard(NpgsqlDataSource source)
{
    public async Task Verify(CancellationToken ct = default)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        if (!await connection.QuerySingleAsync<bool>("""
            select pg_has_role(current_user, 'replica_app', 'MEMBER')
               and not pg_has_role(current_user, 'replica_academic', 'MEMBER')
               and not exists (select 1 from pg_roles r where pg_has_role(current_user, r.oid, 'MEMBER')
                                 and (r.rolsuper or r.rolbypassrls or r.rolcreaterole))
               and not exists (select 1 from pg_namespace n where n.nspname in ('replica', 'replica_meta')
                                 and pg_has_role(current_user, n.nspowner, 'MEMBER'))
               and not pg_has_role(current_user, (select datdba from pg_database where datname = current_database()), 'MEMBER')
            """))
            throw new InvalidOperationException("El servidor web exige un usuario de base limitado, miembro solo de replica_app.");
    }
}
