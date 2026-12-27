using Dapper;
using HeyUni.Application;
using HeyUni.Domain;
using Npgsql;

namespace HeyUni.Infrastructure;

internal sealed class AcademicStore(Database db) : IAcademicStore
{
    private const string Subjects = """
        select o.id as offering_id, s.code, s.name, o.term_code, o.section_code,
               p.required_count, p.completed_count, p.progress_percent
        from replica.student_progress p
        join replica.offering o on (o.university_id, o.id) = (p.university_id, p.offering_id)
        join replica.subject s on (s.university_id, s.id) = (o.university_id, o.subject_id)
        """;

    /// <summary>
    /// Fija la identidad solo durante la transacción (tercer parámetro true). La conexión vuelve al pool sin ella,
    /// así que la siguiente petición no puede heredar el estudiante anterior.
    /// </summary>
    private Task<T> As<T>(Student student, Func<NpgsqlConnection, Task<T>> work, CancellationToken ct) => db.Transaction(async connection =>
    {
        await connection.ExecuteAsync(new CommandDefinition(
            "select set_config('replica.university_id', @university, true), set_config('replica.student_id', @id, true)",
            new { university = student.UniversityId.ToString(), id = student.StudentId.ToString() }, cancellationToken: ct));
        return await work(connection);
    }, ct);

    public Task<AcademicIdentity> Identity(Student student, CancellationToken ct) => As(student, connection =>
        connection.QuerySingleAsync<AcademicIdentity>("select name as university_name from replica.university"), ct);

    public Task<List<Subject>> Library(Student student, CancellationToken ct) => As(student, async connection =>
        (await connection.QueryAsync<Subject>(Subjects + " order by s.name, o.term_code, o.section_code, o.id")).AsList(), ct);

    public Task<SubjectDetail> Detail(Student student, Guid offering, CancellationToken ct) => As(student, async connection =>
    {
        var subject = await connection.QuerySingleOrDefaultAsync<Subject>(Subjects + " where o.id = @offering", new { offering })
            ?? throw new HeyUniException(FailureKind.Unavailable, "unavailable");
        var activities = await connection.QueryAsync<SubjectActivity>("""
            select a.id as activity_id, a.code, a.name, a.required, c.activity_id is not null as completed
            from replica.activity a
            left join replica.activity_completion c on (c.offering_id, c.activity_id) = (a.offering_id, a.id)
            where a.offering_id = @offering order by a.required desc, a.code, a.id
            """, new { offering });
        return new SubjectDetail(subject, activities.AsList());
    }, ct);

    public Task<List<Merit>> Merits(Student student, CancellationToken ct) => As(student, async connection =>
        (await connection.QueryAsync<Merit>("""
            select d.kind, d.title, s.name as subject_name, coalesce(p.points, 0) as points, m.awarded_at
            from replica.student_merit m
            join replica.merit_definition d on d.id = m.merit_id
            left join replica.point_credit p on p.source_key = m.source_key
            left join replica.offering o on o.id = m.offering_id
            left join replica.subject s on s.id = o.subject_id
            order by m.awarded_at desc, m.id
            """)).AsList(), ct);

    public Task<Store> Store(Student student, CancellationToken ct) => As(student, async connection => new Store(
        await connection.QuerySingleOrDefaultAsync<long>("select balance from replica.wallet"),
        (await connection.QueryAsync<StoreItem>("select id, sku, name, points_price, stock from replica.store_item order by points_price, name, id")).AsList(),
        (await connection.QueryAsync<Coupon>("select id, item_name, points_charged, created_at from replica.redemption order by created_at desc, id")).AsList()), ct);

    public Task<Coupon> Redeem(Student student, Redemption redemption, CancellationToken ct) => As(student, connection =>
        connection.QuerySingleAsync<Coupon>(new CommandDefinition("""
            select id, item_name, points_charged, created_at
            from replica.redeem_item(@ItemId, @IdempotencyKey, @ExpectedPoints)
            """, redemption, cancellationToken: ct)), ct);
}
