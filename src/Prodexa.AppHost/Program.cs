var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithImageTag("17")
    .WithDataVolume("prodexa-postgres-age")
    .WithImage("apache/age", "release_PG17_1.7.0")
    .WithImageRegistry("docker.io");

var database = postgres.AddDatabase("prodexa");

builder.AddDotnetProject("prodexa-api", "../Prodexa.API/Prodexa.API.csproj")
    .WithReference(database, connectionName: "Prodexa")
    .WaitFor(database)
    .WithHttpEndpoint(port: 5080)
    .WithExternalHttpEndpoints()
    .WithEnvironment("Prodexa__MigrateOnStartup", "true")
    .WithEnvironment("Prodexa__InitializeAge", "true");

builder.Build().Run();
