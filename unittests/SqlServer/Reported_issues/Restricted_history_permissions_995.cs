using Dapper;
using grate.Configuration;
using grate.Exceptions;
using Microsoft.Data.SqlClient;
using SqlServer.TestInfrastructure;
using TestCommon.TestInfrastructure;

namespace SqlServer.Reported_issues;

[Collection(nameof(SqlServerGrateTestContext))]
public sealed class Restricted_history_permissions_995(SqlServerGrateTestContext context) : IAsyncLifetime
{
    private readonly string _database = TestConfig.RandomDatabase();
    private readonly string _login = $"runner_{Guid.NewGuid():N}";
    private readonly string _password = $"Test!7{Guid.NewGuid():N}";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("grate-995-");

    public async ValueTask InitializeAsync()
    {
        using var admin = context.External.CreateAdminDbConnection();
        await admin.ExecuteAsync(context.Syntax.CreateDatabase(_database, null));

        // CREATE LOGIN requires an identifier and a password literal. Both use only
        // fixed prefixes and hex digits generated for this test.
        await admin.ExecuteAsync($"CREATE LOGIN [{_login}] WITH PASSWORD = '{_password}'");
        using var db = context.External.CreateDbConnection(_database);
        await db.ExecuteAsync($"""
            CREATE USER runner FOR LOGIN [{_login}];
            EXEC(N'CREATE SCHEMA history AUTHORIZATION dbo');
            EXEC(N'CREATE SCHEMA app AUTHORIZATION dbo');
            GRANT CREATE TABLE TO runner;
            GRANT ALTER, REFERENCES, SELECT, INSERT, UPDATE, DELETE ON SCHEMA::history TO runner;
            GRANT ALTER, SELECT, INSERT ON SCHEMA::app TO runner;
            """);
    }

    [Fact]
    public async Task Unchanged_run_cleans_up_temporary_versions_and_pending_scripts_still_run()
    {
        await RunFirstMigration();
        using var db = context.External.CreateDbConnection(_database);
        const string internalVersions = "SELECT id FROM history.GrateVersion ORDER BY id";
        var originalIds = (await db.QueryAsync<long>(internalVersions)).ToArray();
        Assert.NotEmpty(originalIds);
        Assert.Equal(1, await db.QuerySingleAsync<int>("SELECT id FROM app.Probe"));

        await Migrate("unchanged");

        Assert.Equal(originalIds, (await db.QueryAsync<long>(internalVersions)).ToArray());
        Assert.Equal("v1", await db.QuerySingleAsync<string>("SELECT version FROM history.[Version]"));
        Assert.Equal("001.sql", await db.QuerySingleAsync<string>("SELECT script_name FROM history.ScriptsRun"));

        WritePendingScript();
        await Migrate("v2");

        Assert.Equal(originalIds, (await db.QueryAsync<long>(internalVersions)).ToArray());
        Assert.Equal(new[] { 1, 2 }, await db.QueryAsync<int>("SELECT id FROM app.Probe ORDER BY id"));
        Assert.Equal(new[] { ("001.sql", "v1", MigrationStatus.Finished), ("002.sql", "v2", MigrationStatus.Finished) },
            await db.QueryAsync<(string, string, string)>("""
                SELECT s.script_name, v.version, v.status
                FROM history.ScriptsRun s JOIN history.[Version] v ON s.version_id = v.id
                ORDER BY s.id
                """));
    }

    [Theory]
    [InlineData("DENY INSERT ON OBJECT::history.[Version] TO runner", true, 1, 1)]
    [InlineData("DENY UPDATE ON OBJECT::history.[Version] TO runner", true, 2, 2)]
    [InlineData("DENY DELETE ON OBJECT::history.[Version] TO runner", false, 1, 2)]
    public async Task Denied_history_writes_still_fail(string deny, bool pending, int scripts, int versions)
    {
        await RunFirstMigration();
        using var db = context.External.CreateDbConnection(_database);
        await db.ExecuteAsync(deny);
        if (pending)
        {
            WritePendingScript();
        }

        var error = await Assert.ThrowsAsync<SqlException>(() => Migrate("v2"));

        Assert.Equal(229, error.Number);
        Assert.Equal(scripts, await db.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.Probe"));
        Assert.Equal(scripts, await db.QuerySingleAsync<int>("SELECT COUNT(*) FROM history.ScriptsRun"));
        Assert.Equal(versions, await db.QuerySingleAsync<int>("SELECT COUNT(*) FROM history.[Version]"));
    }

    [Fact]
    public async Task Denied_script_history_insert_reports_the_error_and_rolls_back_the_script()
    {
        await RunFirstMigration();
        using var db = context.External.CreateDbConnection(_database);
        await db.ExecuteAsync("DENY INSERT ON OBJECT::history.ScriptsRun TO runner");
        WritePendingScript();

        var failure = await Assert.ThrowsAsync<MigrationFailed>(() => Migrate("v2", transaction: true));

        var script = Assert.IsAssignableFrom<ScriptFailed>(Assert.Single(failure.InnerExceptions));
        Assert.Equal("002.sql", script.File);
        Assert.Equal(229, Assert.IsType<SqlException>(script.DbException).Number);
        Assert.Equal(1, await db.QuerySingleAsync<int>("SELECT id FROM app.Probe"));
        Assert.Equal("001.sql", await db.QuerySingleAsync<string>("SELECT script_name FROM history.ScriptsRun"));
    }

    [Fact]
    public async Task Authorized_reseed_restores_the_last_used_id()
    {
        using var db = context.External.CreateDbConnection(_database);
        await db.ExecuteAsync("""
            CREATE TABLE history.[Owner's versions] (id bigint IDENTITY PRIMARY KEY);
            INSERT INTO history.[Owner's versions] DEFAULT VALUES;
            INSERT INTO history.[Owner's versions] DEFAULT VALUES;
            DELETE FROM history.[Owner's versions] WHERE id = 2;
            """);

        await db.ExecuteAsync(context.Syntax.ResetIdentity("history", "Owner's versions", 1));

        Assert.Equal(2L, await db.QuerySingleAsync<long>(
            "INSERT INTO history.[Owner's versions] OUTPUT INSERTED.id DEFAULT VALUES;"));
    }

    [Fact]
    public async Task Reseed_still_reports_a_missing_identity_column()
    {
        using var db = context.External.CreateDbConnection(_database);
        await db.ExecuteAsync("CREATE TABLE history.NoIdentity (id bigint PRIMARY KEY)");

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.ExecuteAsync(context.Syntax.ResetIdentity("history", "NoIdentity", 0)));

        Assert.Equal(7997, error.Number);
    }

    private Task RunFirstMigration()
    {
        TestConfig.WriteContent(_root.CreateSubdirectory("up"), "001.sql",
            "CREATE TABLE app.Probe (id int PRIMARY KEY); INSERT INTO app.Probe VALUES (1);");
        return Migrate("v1");
    }

    private void WritePendingScript() =>
        TestConfig.WriteContent(_root.CreateSubdirectory("up"), "002.sql", "INSERT INTO app.Probe VALUES (2);");

    private async Task Migrate(string version, bool transaction = false)
    {
        var connection = new SqlConnectionStringBuilder(context.ConnectionString(_database))
        {
            IntegratedSecurity = false,
            UserID = _login,
            Password = _password,
            Pooling = false
        };
        await using var migrator = context.Migrator.WithConfiguration(builder => builder
            .WithConnectionString(connection.ConnectionString)
            .WithAdminConnectionString(connection.ConnectionString)
            .DoNotCreateDatabase()
            .WithTransaction(transaction)
            .WithSchema("history")
            .WithSqlFilesDirectory(_root)
            .WithOutputFolder(_root.CreateSubdirectory("output"))
            .WithVersion(version));
        await migrator.Migrate();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await context.DropDatabase(_database);
            using var admin = context.External.CreateAdminDbConnection();
            await admin.ExecuteAsync($"IF SUSER_ID(@login) IS NOT NULL DROP LOGIN [{_login}]", new { login = _login });
        }
        finally
        {
            _root.Delete(recursive: true);
        }
    }
}
