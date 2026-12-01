using Grate.Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);
var password = builder.AddParameter("password", secret: true);
var database = builder.AddPostgres("postgres", password: password)
    .WithImageTag("16")
    .WithDataVolume("grate-aspire-example-postgres")
    .AddDatabase("appdb");

var migration = database.AddGrateMigration()
    .WithScriptsFolder("../db");

builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithHttpEndpoint(name: "http")
    .WithReference(database)
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(migration);

await builder.Build().RunAsync();
