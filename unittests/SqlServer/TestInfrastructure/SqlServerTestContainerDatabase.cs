using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Networks;
using Microsoft.Extensions.Logging;
using TestCommon.TestInfrastructure;
using Testcontainers.MsSql;

namespace SqlServer.TestInfrastructure;

// ReSharper disable once ClassNeverInstantiated.Global
public record SqlServerTestContainerDatabase(
    GrateTestConfig GrateTestConfig,
    ILogger<SqlServerTestContainerDatabase> Logger,
    INetwork Network)
    : TestContainerDatabase(GrateTestConfig)
{
    public override string DockerImage => GrateTestConfig.DockerImage ?? "mcr.microsoft.com/mssql/server:2022-latest";
    protected override int InternalPort => MsSqlBuilder.MsSqlPort;
    protected override string NetworkAlias => "sqlserver-test-container";

    protected override IContainer InitializeTestContainer()
    {
        var image = new DockerImage(DockerImage);
        var builder = new MsSqlBuilder(image)
            .WithPassword(AdminPassword)
            .WithPortBinding(InternalPort, true)
            .WithNetwork(Network)
            .WithNetworkAliases(NetworkAlias)
            .WithLogger(Logger);

        if (IsAzureSql(image))
        {
            // The Azure SQL preview uses the image's native platform and the
            // module's sqlcmd readiness probe. It does not change server collation.
            return builder.Build();
        }

        return builder
            .WithEnvironment("DOCKER_DEFAULT_PLATFORM", "linux/amd64")
            .WithEnvironment("MSSQL_COLLATION", "Danish_Norwegian_CI_AS")
            // SELECT 1 succeeds before MSSQL_COLLATION finishes reindexing the
            // system databases. Test connections can prevent its exclusive lock
            // and shut the server down with errors 5030/3434 (exit 255).
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilMessageIsLogged("The default collation was successfully changed.",
                    wait => wait.WithTimeout(TimeSpan.FromMinutes(2))))
            .Build();
    }

    internal static bool IsAzureSql(IImage image) =>
        string.Equals(image.Registry, "mcr.microsoft.com", StringComparison.OrdinalIgnoreCase)
        && image.Repository == "mssql/azure-sql-db-server";

    // The local preview presents a self-signed certificate.
    private string EncryptionOptions => IsAzureSql(TestContainer.Image)
        ? "Encrypt=true;TrustServerCertificate=true"
        : "Encrypt=false";

    public override string AdminConnectionString =>
        $"Data Source={Hostname},{Port};Initial Catalog=master;User Id=sa;Password={AdminPassword};{EncryptionOptions};Pooling=false;Connect Timeout=5";

    public override string ConnectionString(string database) =>
        SqlServerScopedPooling.TargetConnectionString(
            $"Data Source={Hostname},{Port};Initial Catalog={database};User Id=sa;Password={AdminPassword};{EncryptionOptions};Pooling=false;Connect Timeout=5");

    public override string UserConnectionString(string database) =>
        $"Data Source={Hostname},{Port};Initial Catalog={database};User Id=zorro;Password=batmanZZ4;{EncryptionOptions};Pooling=false;Connect Timeout=5"; // timeout = 5s will increase the test execution time, however, it will reduce the risk of transient connection issues in CI environments, which can be more common with SQL Server containers, especially in SQL Server 2025

}
