using grate.Infrastructure;
using Microsoft.Data.SqlClient;

namespace grate.SqlServer.Infrastructure;

public readonly struct SqlServerSyntax : ISyntax
{
    private static readonly IStatementSplitter _statementSplitter = new SqlServerStatementSplitter();
    public IStatementSplitter StatementSplitter => _statementSplitter;

    public string CurrentDatabase => "SELECT DB_NAME()";
    public string ListDatabases => "SELECT name FROM sys.databases";
    public string CreateDatabase(string databaseName, string? _) => @$"CREATE DATABASE ""{databaseName}""";
    public string DropDatabase(string databaseName) => @$"USE master; 
                        IF EXISTS(SELECT * FROM sysdatabases WHERE [name] = '{databaseName}') 
                        BEGIN 
                            ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE                            
                            DROP DATABASE [{databaseName}] 
                        END";
    public string TableWithSchema(string schemaName, string tableName) => $"{schemaName}.[{tableName}]";
    public string ReturnId => ";SELECT @@IDENTITY";
    public string LimitN(string sql, int n) => $"TOP {n}\n" + sql;

    public string ResetIdentity(string schemaName, string tableName, long _)
    {
        // FROM needs an identifier, while DBCC CHECKIDENT takes the qualified name as a literal.
        using var builder = new SqlCommandBuilder();
        var table = $"{builder.QuoteIdentifier(schemaName)}.{builder.QuoteIdentifier(tableName)}";
        var literal = table.Replace("'", "''", StringComparison.Ordinal);

        return $"""
            DECLARE @max bigint = (SELECT ISNULL(MAX([id]), 0) FROM {table});
            BEGIN TRY
                DBCC CHECKIDENT (N'{literal}', RESEED, @max);
            END TRY
            BEGIN CATCH
                -- A login allowed to delete the temporary version may lack DBCC permission.
                -- An identity gap is harmless. Propagate every other error.
                IF ERROR_NUMBER() <> 2557
                    THROW;
            END CATCH;
            """;
    }
}
