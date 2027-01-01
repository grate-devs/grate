using System.Data.Common;
using grate.Configuration;
using grate.Exceptions;
using grate.Infrastructure;
using grate.Infrastructure.Npgsql;
using grate.Migration;
using grate.postgresql.Infrastructure;
using grate.PostgreSql.Infrastructure;
using Microsoft.Extensions.Logging;
using Npgsql;
namespace grate.PostgreSql.Migration;

public record PostgreSqlDatabase : AnsiSqlDatabase
{
    public override string MasterDatabaseName => "postgres";
    public override string DatabaseType => Type;
    public PostgreSqlDatabase(ILogger<PostgreSqlDatabase> logger)
        : base(logger, Syntax)
    { }

    public static string Type => "postgresql";
    public static ISyntax Syntax { get; } = new PostgreSqlSyntax();

    public override bool SupportsDdlTransactions => true;
    public override bool SupportsSchemas => true;
    protected override DbConnection GetSqlConnection(string? connectionString) => new NpgsqlConnection(connectionString);

    public override Task RestoreDatabase(string backupPath)
    {
        throw new NotImplementedException("Restoring a database from file is not currently supported for  Postgresql.");
    }

    public override IEnumerable<string> GetStatements(string sql)
        => NativeSqlQueryParser.Split(sql);

    private static bool MayContainAtomicBody(string sql) =>
        sql.Contains("ATOMIC", StringComparison.OrdinalIgnoreCase) &&
        sql.Contains("BEGIN", StringComparison.OrdinalIgnoreCase);

    protected override async Task ExecuteScriptBatch(DbConnection connection, string sql, int? timeout, string? scriptName)
    {
        // DbMigrator has already split the script. A parameterless batch command sends
        // one statement verbatim, so Npgsql won't split BEGIN ATOMIC again at its inner semicolons.
        if (scriptName is null || !MayContainAtomicBody(sql))
        {
            await base.ExecuteScriptBatch(connection, sql, timeout, scriptName);
            return;
        }

        Logger.LogTrace("SQL: {Sql}", sql);
        await using var batch = connection.CreateBatch();
        batch.BatchCommands.Add(new NpgsqlBatchCommand(sql));
        if (timeout.HasValue)
        {
            batch.Timeout = timeout.Value;
        }

        await batch.ExecuteNonQueryAsync();
    }

    public override void ThrowScriptFailed(MigrationsFolder folder, string file, string? scriptText, Exception exception)
    {
        throw new PostgreSqlScriptFailed(folder, file, scriptText, exception);
    }
}
