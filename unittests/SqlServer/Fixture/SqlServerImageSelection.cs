using DotNet.Testcontainers.Images;
using SqlServer.TestInfrastructure;

namespace SqlServer.Fixture;

public class SqlServerImageSelection
{
    [Theory]
    [InlineData("mcr.microsoft.com/mssql/azure-sql-db-server:latest", true)]
    [InlineData("MCR.MICROSOFT.COM/mssql/azure-sql-db-server:latest", true)]
    [InlineData("mcr.microsoft.com/mssql/server:2022-latest", false)]
    [InlineData("registry.example/mssql/azure-sql-db-server:latest", false)]
    public void Only_the_official_Azure_SQL_image_uses_the_preview_fixture(string reference, bool expected)
    {
        Assert.Equal(expected, SqlServerTestContainerDatabase.IsAzureSql(new DockerImage(reference)));
    }
}
