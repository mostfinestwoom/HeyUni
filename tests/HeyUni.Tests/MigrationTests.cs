using System.Security.Cryptography;
using System.Text;
using HeyUni.Infrastructure;

namespace HeyUni.Tests;

public class MigrationTests(TestApp app)
{
    /// <summary>Una migración aplicada no se edita. Si esta prueba falla, el cambio va en una migración nueva.</summary>
    [Fact]
    public void Inherited_migrations_are_byte_for_byte_identical() => Assert.Equal(
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "inherited-migrations.sha256")),
        DatabaseSetup.Migrations().Where(file => file.Version <= 12)
            .Select(file => $"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(file.Sql)))}  {file.Name}"));

    [Fact]
    public async Task Setup_can_be_repeated_without_changes()
    {
        const string state = "select (select count(*) from replica_meta.schema_versions) * 1000 + (select count(*) from replica.access_account where login_identifier like 'demo.%')";
        var before = await app.Sql<long>(state);
        await DatabaseSetup.Migrate(app.Migrator, app.Runtime);
        await DatabaseSetup.Seed(app.Migrator);
        Assert.Equal(before, await app.Sql<long>(state));
        Assert.Equal(DatabaseSetup.Migrations().Count() * 1000 + 5, before);
    }
}
