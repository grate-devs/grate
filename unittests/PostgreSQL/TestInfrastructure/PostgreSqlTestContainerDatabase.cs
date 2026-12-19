using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TestCommon.TestInfrastructure;

// ReSharper disable once ClassNeverInstantiated.Global
public record PostgreSqlTestContainerDatabase(
    GrateTestConfig GrateTestConfig,
    ILogger<PostgreSqlTestContainerDatabase> Logger,
    INetwork Network
    )
    : TestContainerDatabase(GrateTestConfig)
{
    public override string DockerImage => GrateTestConfig.DockerImage ?? "postgres:16";
    protected override int InternalPort => PostgreSqlBuilder.PostgreSqlPort;
    protected override string NetworkAlias => "postgresql-test-container";

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();

        if (Logger.IsEnabled(LogLevel.Information))
        {
            await using var connection = new NpgsqlConnection(External.AdminConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SHOW server_version", connection);
            var version = (string?)await command.ExecuteScalarAsync();
            Logger.LogInformation("PostgreSQL server version: {ServerVersion}", version);
        }
    }

    protected override IContainer InitializeTestContainer()
    {
        return new PostgreSqlBuilder(DockerImage)
            .WithPassword(AdminPassword)
            .WithPortBinding(InternalPort, true)
            .WithNetworkAliases(NetworkAlias)
            .WithNetwork(Network)
            .WithLogger(Logger)
            .Build();
    }

    public override string AdminConnectionString =>
        $"Host={Hostname};Port={Port};Database=postgres;Username=postgres;Password={AdminPassword};Include Error Detail=true;Pooling=false";


    public override string ConnectionString(string database) =>
        $"Host={Hostname};Port={Port};Database={database};Username=postgres;Password={AdminPassword};Include Error Detail=true;Pooling=false";

    public override string UserConnectionString(string database) =>
        $"Host={Hostname};Port={Port};Database={database};Username=postgres;Password={AdminPassword};Include Error Detail=true;Pooling=false";


}

