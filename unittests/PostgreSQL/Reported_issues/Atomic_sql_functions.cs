using Dapper;
using grate.Configuration;
using grate.Exceptions;
using grate.Migration;
using Npgsql;
using PostgreSQL.TestInfrastructure;
using TestCommon.TestInfrastructure;

namespace PostgreSQL.Reported_issues;

[Collection(nameof(PostgreSqlGrateTestContext))]
public sealed class Atomic_sql_functions(PostgreSqlGrateTestContext context) : IAsyncDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("grate-atomic-");
    private readonly string _database = TestConfig.RandomDatabase();

    private const string Function = """
        CREATE FUNCTION add_one(i int) RETURNS int
        LANGUAGE sql
        BEGIN ATOMIC
          SELECT i + 1;
        END;
        """;

    [Theory]
    [InlineData("BEGIN ATOMIC")]
    [InlineData("BEGIN /* outer /* nested */ comment */ -- line comment\nATOMIC")]
    public async Task Migration_creates_the_function_and_runs_the_following_statement(string beginAtomic)
    {
        var sql = Function.Replace("BEGIN ATOMIC", beginAtomic) + "\nCREATE TABLE result AS SELECT add_one(1) AS value;";
        await using var migrator = await CreateMigrator(sql, transaction: true);
        await migrator.Migrate();

        using var connection = context.External.CreateDbConnection(_database);
        Assert.Equal(42, await connection.QuerySingleAsync<int>("SELECT add_one(41)"));
        Assert.Equal(2, await connection.QuerySingleAsync<int>("SELECT value FROM result"));
        Assert.Equal(sql, await connection.QuerySingleAsync<string>("""
            SELECT text_of_script FROM grate."ScriptsRun" WHERE script_name = '001.sql'
            """));
    }

    [Fact]
    public async Task Routine_keywords_can_also_be_column_names_and_aliases()
    {
        const string sql = """
            SELECT begin atomic FROM (VALUES (1)) AS t("begin");
            CREATE OR REPLACE FUNCTION get_value() RETURNS int LANGUAGE sql
            BEGIN ATOMIC
              SELECT begin atomic FROM (VALUES (1)) AS t("begin");
              SELECT t.end FROM (VALUES (1)) AS t("end");
              SELECT 2 AS case;
              SELECT 42 end;
            END;
            CREATE TABLE result AS SELECT get_value() AS value;
            """;
        await using var migrator = await CreateMigrator(sql, transaction: true);
        await migrator.Migrate();

        using var connection = context.External.CreateDbConnection(_database);
        Assert.Equal(42, await connection.QuerySingleAsync<int>("SELECT value FROM result"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failure_after_the_function_records_only_the_failing_statement_and_respects_transaction(bool transaction)
    {
        const string failure = "SELECT 1 / 0";
        await using var migrator = await CreateMigrator(Function + "\n" + failure + ";", transaction);
        var error = await Assert.ThrowsAsync<MigrationFailed>(migrator.Migrate);
        Assert.Contains(PostgresErrorCodes.DivisionByZero, error.Message);

        using var connection = context.External.CreateDbConnection(_database);
        Assert.Equal(!transaction, await connection.QuerySingleAsync<bool>(
            "SELECT to_regprocedure('add_one(integer)') IS NOT NULL"));
        Assert.Empty(await connection.QueryAsync<string>("""
            SELECT script_name FROM grate."ScriptsRun"
            """));
        Assert.Equal(failure, await connection.QuerySingleAsync<string>("""
            SELECT erroneous_part_of_script FROM grate."ScriptsRunErrors" WHERE script_name = '001.sql'
            """));
    }

    private async Task<IGrateMigrator> CreateMigrator(string sql, bool transaction)
    {
        using var admin = context.External.CreateAdminDbConnection();
        var version = await admin.QuerySingleAsync<int>("SELECT current_setting('server_version_num')::int");
        Assert.SkipWhen(version < 140000, "SQL-standard function bodies require PostgreSQL 14 or later.");

        File.WriteAllText(Path.Combine(_root.CreateSubdirectory("up").FullName, "001.sql"), sql);
        return context.Migrator.WithConfiguration(context.Migrator.Configuration with
        {
            ConnectionString = context.ConnectionString(_database),
            AdminConnectionString = context.AdminConnectionString,
            SqlFilesDirectory = _root,
            OutputPath = _root.CreateSubdirectory("output"),
            Folders = Folders.Default,
            Transaction = transaction,
            NonInteractive = true,
            CreateDatabase = true
        });
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await context.DropDatabase(_database);
        }
        finally
        {
            _root.Delete(recursive: true);
        }
    }
}
