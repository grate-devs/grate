using grate.Infrastructure.Npgsql;

namespace Basic_tests.Infrastructure;

public class PostgreSqlStatementTests
{
    [Fact]
    public void Preserves_the_atomic_body_and_splits_the_following_call()
    {
        const string function = """
            CREATE FUNCTION add_one(i int) RETURNS int
            LANGUAGE sql
            BEGIN ATOMIC
              SELECT i + 1;
            END
            """;
        const string call = "SELECT add_one(41)";

        Assert.Equal(new[] { function, call }, ReflectionNpgsqlQueryParser.Split($"{function}; {call};"));
    }

    [Fact]
    public void Only_an_unquoted_end_at_a_statement_boundary_closes_the_body()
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
            ReflectionNpgsqlQueryParser.Split($"SELECT 1;{procedure};\nSELECT 2;"));
    }

    [Theory]
    [InlineData("SELECT 1")]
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
            ReflectionNpgsqlQueryParser.Split($"BEGIN; {statement}; END; SELECT 2;"));
    }
}
