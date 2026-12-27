using System.Net;
using System.Text.Json;
using Dapper;
using HeyUni.Application;
using HeyUni.Domain;
using Npgsql;

namespace HeyUni.Tests;

public class AcademicTests(TestApp app)
{
    [Fact]
    public async Task Library_shows_progress_and_distinguishes_no_requirements_from_zero()
    {
        var alba = await app.Demo();
        var library = (await alba.Get<List<Subject>>("/api/me/library")).ToDictionary(subject => subject.Code);
        Assert.Equal(5, library.Count);
        Assert.Equal((75m, 100m, 0m, null), (library["PRO-201"].ProgressPercent, library["MAT-102"].ProgressPercent, library["RED-201"].ProgressPercent, library["SEM-103"].ProgressPercent));
        var detail = await alba.Get<SubjectDetail>($"/api/me/library/{library["PRO-201"].OfferingId}");
        Assert.Equal((5, 3), (detail.Activities.Count, detail.Activities.Count(activity => activity.Completed)));
        Assert.Equal("Universidad Aurora", (await alba.Get<JsonElement>("/api/me")).GetProperty("university").GetString());
        Assert.Equal(450, (await alba.Get<List<Merit>>("/api/me/merits")).Sum(merit => merit.Points));
    }

    [Fact]
    public async Task Students_only_see_their_own_data_even_on_a_shared_connection()
    {
        var store = app.Service<IAcademicStore>();
        var bruno = await Student("demo.bruno"); var celia = await Student("demo.celia"); var alba = await Student("demo.alba");
        Assert.Equal(["PRO-201", "RED-201"], (await store.Library(bruno, default)).Select(subject => subject.Code).Order());
        var other = Assert.Single(await store.Library(celia, default));
        Assert.Equal("ARQ-301", other.Code);
        await Assert.ThrowsAsync<HeyUniException>(() => store.Detail(alba, other.OfferingId, default));

        // Al devolver la conexión, la identidad desaparece: sin contexto, RLS no deja ver ninguna fila.
        await using var connection = new NpgsqlConnection(app.Runtime + ";Maximum Pool Size=1");
        await connection.OpenAsync();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await connection.ExecuteAsync("select set_config('replica.university_id', @u, true), set_config('replica.student_id', @s, true)",
                new { u = alba.UniversityId.ToString(), s = alba.StudentId.ToString() });
            Assert.Equal(5, await connection.ExecuteScalarAsync<int>("select count(*) from replica.enrollment"));
            await transaction.CommitAsync();
        }
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>("select count(*) from replica.enrollment"));
    }

    [Fact]
    public async Task Account_without_academic_link_has_no_library_or_store()
    {
        var user = await app.Register();
        foreach (var path in new[] { "library", "merits", "store" })
            await user.Http.Rejects(HttpStatusCode.Forbidden, "academic_link_required", HttpMethod.Get, $"/api/me/{path}");
    }

    [Fact]
    public async Task Redemption_charges_once_and_rejects_a_changed_price()
    {
        var (student, item) = await Shopper(balance: 100, price: 40, stock: 5);
        var store = app.Service<IAcademicStore>();
        var request = new Redemption(item, Guid.NewGuid(), 40);
        var coupons = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => store.Redeem(student, request, default)));
        Assert.Single(coupons.Distinct());
        Assert.Equal(60, (await store.Store(student, default)).Balance);

        await Fails("price_changed", () => store.Redeem(student, new(item, Guid.NewGuid(), 39), default));
        await store.Redeem(student, new(item, Guid.NewGuid(), 40), default);
        await Fails("insufficient_points", () => store.Redeem(student, new(item, Guid.NewGuid(), 40), default));
        var final = await store.Store(student, default);
        Assert.Equal((20, 3, 2), (final.Balance, Assert.Single(final.Items).Stock, final.Coupons.Count));
    }

    [Fact]
    public async Task Last_unit_is_sold_once()
    {
        var (student, item) = await Shopper(balance: 1000, price: 10, stock: 1);
        var store = app.Service<IAcademicStore>();
        var attempts = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            try { await store.Redeem(student, new(item, Guid.NewGuid(), 10), default); return "ok"; }
            catch (HeyUniException failure) { return failure.Code; }
        }));
        Assert.Equal(1, attempts.Count(result => result == "ok"));
        Assert.Equal(5, attempts.Count(result => result == "out_of_stock"));
        Assert.Equal(990, (await store.Store(student, default)).Balance);
    }

    [Fact]
    public async Task Redemption_works_over_http()
    {
        var alba = await app.Demo();
        var item = (await alba.Get<Store>("/api/me/store")).Items.Single(entry => entry.Sku == "PEGATINAS");
        await alba.Rejects(HttpStatusCode.NotFound, "unavailable", HttpMethod.Post, "/api/me/store/redemptions",
            new { itemId = Guid.NewGuid(), idempotencyKey = Guid.NewGuid(), expectedPoints = 40 });
        var coupon = await alba.Post<Coupon>("/api/me/store/redemptions", new { itemId = item.Id, idempotencyKey = Guid.NewGuid(), expectedPoints = item.PointsPrice });
        Assert.Contains((await alba.Get<Store>("/api/me/store")).Coupons, saved => saved == coupon);
    }

    private static async Task Fails(string code, Func<Task> action) => Assert.Equal(code, (await Assert.ThrowsAsync<HeyUniException>(action)).Code);

    private async Task<Student> Student(string login) => new(
        await app.Sql<Guid>("select university_id from replica.access_account where login_identifier = @login", new { login }),
        await app.Sql<Guid>("select student_id from replica.access_account where login_identifier = @login", new { login }));

    private async Task<(Student, Guid Item)> Shopper(long balance, long price, int stock)
    {
        var student = new Student(Guid.NewGuid(), Guid.NewGuid()); var item = Guid.NewGuid();
        await app.Sql<object>("""
            insert into replica.university(id, code, name) values (@UniversityId, @UniversityId::text, 'Universidad');
            insert into replica.student(id, university_id, alias) values (@StudentId, @UniversityId, 'Cliente');
            insert into replica.wallet(university_id, student_id, balance) values (@UniversityId, @StudentId, @balance);
            insert into replica.store_item(id, university_id, sku, name, points_price, stock) values (@item, @UniversityId, 'SKU', 'Artículo', @price, @stock);
            """, new { student.UniversityId, student.StudentId, balance, item, price, stock });
        return (student, item);
    }
}
