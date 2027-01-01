namespace grate.Infrastructure.Npgsql;

/// <summary>
/// Retained for callers of the original public API. All splitting uses the local parser.
/// </summary>
public static class ReflectionNpgsqlQueryParser
{
    public static IEnumerable<string> Split(string sql) => NativeSqlQueryParser.Split(sql);
}
