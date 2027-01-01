using grate.Infrastructure.Npgsql;

namespace Basic_tests.Infrastructure;

public class PostgreSqlStatementTests
{
    private const string Function = """
        CREATE FUNCTION add_one(i int) RETURNS int
        LANGUAGE sql
        BEGIN ATOMIC
          SELECT i + 1;
        END
        """;
    private const string Call = "SELECT add_one(41)";

    [Fact]
    public void Preserves_the_atomic_body_and_splits_the_following_call()
    {
        Assert.Equal(new[] { Function, Call }, NativeSqlQueryParser.Split($"{Function}; {Call};"));
    }

    [Fact]
    public void Legacy_reflection_entry_point_preserves_the_same_atomic_body()
    {
        Assert.Equal(new[] { Function, Call }, ReflectionNpgsqlQueryParser.Split($"{Function}; {Call};"));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData(" -- comment\n")]
    [InlineData(" /* outer /* inner */ comment */ ")]
    public void Case_end_does_not_close_a_multi_statement_atomic_body(string separator)
    {
        var function = $"CREATE FUNCTION f() RETURNS int LANGUAGE sql BEGIN{separator}ATOMIC " +
                       "SELECT 1; SELECT CASE WHEN true THEN 2 END; END";

        Assert.Equal(new[] { function, "SELECT 1" }, NativeSqlQueryParser.Split($"{function}; SELECT 1"));
    }

    [Fact]
    public void Ignores_quoted_or_commented_keywords_in_a_procedure()
    {
        const string procedure = """
            -- BEGIN ATOMIC
            CREATE OR REPLACE PROCEDURE log_value(i int) LANGUAGE sql
            begin /* nested /* END; */ comment */ AtOmIc
              INSERT INTO log VALUES (CASE WHEN i > 0 THEN 'yes' ELSE 'no' END);
              SELECT CASE WHEN i = 0 THEN 1 ELSE 0 END;
              -- END;
              INSERT INTO log VALUES ($tag$; END; $tag$);
              /* END; */ INSERT INTO log ("END;") VALUES ('; END;');
            enD
            """;

        Assert.Equal(new[] { "SELECT 1", procedure, "SELECT 2" },
            NativeSqlQueryParser.Split($"SELECT 1;{procedure};\nSELECT 2;"));
    }

    [Theory]
    [InlineData("SELECT 1 AS end")]
    [InlineData("SELECT 1 end")]
    [InlineData("SELECT begin atomic FROM (VALUES (42)) AS t(\"begin\")")]
    [InlineData("SELECT 1 AS /* label */ case")]
    [InlineData("SELECT t.end FROM (VALUES (1)) AS t(\"end\")")]
    public void Identifiers_do_not_change_the_body_depth(string statement)
    {
        var function = $"CREATE OR REPLACE FUNCTION f() RETURNS int LANGUAGE sql BEGIN ATOMIC {statement}; END";

        Assert.Equal(new[] { function, "SELECT f()" }, NativeSqlQueryParser.Split($"{function}; SELECT f();"));
    }

    [Theory]
    [InlineData("SELECT 1")]
    [InlineData("SELECT begin atomic FROM (VALUES (1)) AS t(\"begin\")")]
    [InlineData("SELECT t.begin atomic FROM (VALUES (1)) AS t(\"begin\")")]
    [InlineData("SELECT E'can\\'t; BEGIN ATOMIC; END;'")]
    [InlineData("SELECT 'BEGIN ATOMIC; END;' AS \"BEGIN ATOMIC\"")]
    [InlineData("/* CREATE FUNCTION f() BEGIN ATOMIC */ SELECT 1")]
    [InlineData("CREATE FUNCTION f() RETURNS int LANGUAGE sql AS $$ SELECT 42; $$")]
    [InlineData("CREATE FUNCTION begin.atomic() RETURNS int LANGUAGE sql AS $$ SELECT 42; $$")]
    [InlineData("CREATE FUNCTION f() RETURNS text LANGUAGE sql AS $$ SELECT 'BEGIN ATOMIC;'; $$")]
    [InlineData("CREATE FUNCTION f() RETURNS text LANGUAGE sql AS $body$ SELECT 'BEGIN ATOMIC;'; $body$")]
    public void Leaves_ordinary_statement_boundaries_unchanged(string statement)
    {
        Assert.Equal(new[] { "BEGIN", statement, "END", "SELECT 2" },
            NativeSqlQueryParser.Split($"BEGIN; {statement}; END; SELECT 2;"));
    }
}
