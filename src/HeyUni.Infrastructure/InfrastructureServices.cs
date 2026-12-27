using HeyUni.Application;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace HeyUni.Infrastructure;

public static class InfrastructureServices
{
    /// <param name="timeZone">Decide cuándo empieza «hoy» en la cuota diaria. Sin fijarla dependería del servidor, casi siempre en UTC.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, string timeZone) => services
        .AddSingleton(NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connectionString) { Timezone = timeZone }))
        .AddSingleton<Database>()
        .AddSingleton<RuntimeIdentityGuard>()
        .AddSingleton<IPasswordVault, PasswordVault>()
        .AddSingleton<IAccountStore, AccountStore>()
        .AddSingleton<ICommunityStore, CommunityStore>()
        .AddSingleton<IAcademicStore, AcademicStore>()
        .AddSingleton<AccountService>();
}
