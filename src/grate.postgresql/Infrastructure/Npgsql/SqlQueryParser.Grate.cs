namespace grate.Infrastructure.Npgsql;

// Local lookahead for Npgsql #6779. Keep the SQL text intact for execution and history.
sealed partial class SqlQueryParser
{
    // BEGIN and ATOMIC are both legal names in e.g. SELECT begin atomic FROM t.
    private static bool IsRoutineDefinition(string sql, int start)
    {
        var pos = SkipTrivia(sql, start);
        if (!IsKeyword(sql, pos, "create"))
        {
            return false;
        }

        pos = SkipTrivia(sql, pos + "create".Length);
        if (IsKeyword(sql, pos, "or"))
        {
            pos = SkipTrivia(sql, pos + "or".Length);
            if (!IsKeyword(sql, pos, "replace"))
            {
                return false;
            }
            pos = SkipTrivia(sql, pos + "replace".Length);
        }

        return IsKeyword(sql, pos, "function") || IsKeyword(sql, pos, "procedure");
    }

    // SQL permits line comments and nested block comments wherever whitespace is allowed,
    // including between BEGIN and ATOMIC.
    private static int SkipTrivia(string sql, int pos)
    {
        var depth = 0;
        while (pos < sql.Length)
        {
            var rest = sql.AsSpan(pos);
            if (rest.StartsWith("/*", StringComparison.Ordinal))
            {
                depth++;
                pos += 2;
            }
            else if (depth > 0 && rest.StartsWith("*/", StringComparison.Ordinal))
            {
                depth--;
                pos += 2;
            }
            else if (depth > 0 || char.IsWhiteSpace(sql[pos]))
            {
                pos++;
            }
            else if (rest.StartsWith("--", StringComparison.Ordinal))
            {
                var newline = rest.IndexOfAny('\r', '\n');
                pos = newline < 0 ? sql.Length : pos + newline;
            }
            else
            {
                break;
            }
        }
        return pos;
    }
}
