using grate.Infrastructure.Npgsql;

namespace PostgreSQL.Infrastructure;

public class NpgsqlQueryParser_
{
    [Fact]
    public void Can_split_create_index_concurrently()
    {
        string[] statements =
        [
            "\nDROP INDEX IF EXISTS IX_column1 CASCADE",
            """
            CREATE INDEX CONCURRENTLY IX_column1 ON public.table1
                USING btree
                (
                  column1
                )
            """,
            "DROP INDEX IF EXISTS IX_column2 CASCADE",
            """
            CREATE INDEX CONCURRENTLY IX_column2 ON public.table1
                USING btree
                (
                  column2
                )
            """
        ];
        var script = string.Join(";\n\n", statements) + ";\n";

        Assert.Equal(statements, NativeSqlQueryParser.Split(script));
    }
}
