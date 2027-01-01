namespace grate.Infrastructure.Npgsql;

/// <summary>Splits migration SQL with the local copy of Npgsql's parser.</summary>
public static class NativeSqlQueryParser
{
    public static IEnumerable<string> Split(string sql)
    {
        var command = new DummyNpgsqlCommand(sql);
        new SqlQueryParser().ParseRawQuery(command);
        return command.InternalBatchCommands.Select(batch => batch.FinalCommandText!);
    }
}
