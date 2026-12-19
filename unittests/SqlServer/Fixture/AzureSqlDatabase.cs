using System.Runtime.InteropServices;
using Dapper;
using SqlServer.TestInfrastructure;
using TestCommon.TestInfrastructure;

namespace SqlServer.Fixture;

[Collection(nameof(SqlServerGrateTestContext))]
public class AzureSqlDatabase(SqlServerGrateTestContext context)
{
    [Fact(Explicit = true)]
    public async Task Native_arm64_engine_applies_one_time_migrations_once()
    {
        var fixture = Assert.IsType<SqlServerTestContainerDatabase>(context.TestDatabase);
        Assert.Equal(Architecture.Arm64, RuntimeInformation.OSArchitecture);
        var architecture = await fixture.TestContainer.ExecAsync(["uname", "-m"], TestContext.Current.CancellationToken);
        Assert.Equal(0L, architecture.ExitCode);
        Assert.Equal("aarch64", architecture.Stdout.Trim());

        IGrateTestContext host = context;
        var database = TestConfig.RandomDatabase();
        using var admin = host.CreateAdminDbConnection();
        const string countDatabases = "SELECT COUNT(*) FROM sys.databases WHERE name = @database";
        Assert.Equal(0, await admin.QuerySingleAsync<int>(countDatabases, new { database }));

        var scripts = TestConfig.CreateRandomTempDirectory();
        var config = host.DefaultConfiguration with
        {
            ConnectionString = host.ConnectionString(database),
            SqlFilesDirectory = scripts
        };

        try
        {
            var up = TestConfig.Wrap(scripts, "up");
            TestConfig.WriteContent(up, "01_create_table.sql", "CREATE TABLE dbo.marker (value int NOT NULL);");
            TestConfig.WriteContent(up, "02_insert_marker.sql", "INSERT INTO dbo.marker (value) VALUES (42);");

            for (var run = 1; run <= 2; run++)
            {
                await using var migrator = host.Migrator.WithConfiguration(config);
                await migrator.Migrate();

                Assert.Equal(1, await admin.QuerySingleAsync<int>(countDatabases, new { database }));
                using var target = host.CreateDbConnection(database);
                Assert.Equal(database, await target.QuerySingleAsync<string>("SELECT DB_NAME()"));
                Assert.Equal(5, await target.QuerySingleAsync<int>("SELECT CAST(SERVERPROPERTY('EngineEdition') AS int)"));
                Assert.Equal([42], await target.QueryAsync<int>("SELECT value FROM dbo.marker"));
                Assert.Equal(["01_create_table.sql", "02_insert_marker.sql"], await target.QueryAsync<string>(
                    "SELECT script_name FROM grate.ScriptsRun ORDER BY id"));
                Assert.Equal(0, await target.QuerySingleAsync<int>("SELECT COUNT(*) FROM grate.ScriptsRunErrors"));
            }
        }
        finally
        {
            // The fixture removes the disposable container and its database.
            scripts.Delete(true);
            config.OutputPath.Delete(true);
        }
    }
}
