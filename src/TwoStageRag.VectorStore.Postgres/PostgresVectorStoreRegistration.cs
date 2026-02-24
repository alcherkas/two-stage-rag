using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TwoStageRag.Shared;

namespace TwoStageRag.VectorStore.Postgres;

public static class PostgresVectorStoreRegistration
{
    public static IServiceCollection AddPostgresVectorStore(
        this IServiceCollection services,
        string connectionString)
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        dataSourceBuilder.UseVector();

        services.AddSingleton(dataSourceBuilder.Build());
        services.AddSingleton<IVectorStore, PostgresVectorStore>();

        return services;
    }
}
