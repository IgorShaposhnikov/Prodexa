var builder = DistributedApplication.CreateBuilder(args);

// A persistent data volume must use a configured password, not a per-launch fallback.
var postgresPassword = builder.AddParameter("postgres-password", secret: true);

var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImageTag("17")
    .WithDataVolume("prodexa-postgres-age")
    .WithImage("apache/age", "release_PG17_1.7.0")
    .WithImageRegistry("docker.io");

var database = postgres.AddDatabase("prodexa");

var api = builder.AddDotnetProject("prodexa-api", "../Prodexa.API/Prodexa.API.csproj")
    .WithReference(database, connectionName: "Prodexa")
    .WaitFor(database)
    .WithHttpEndpoint(port: 5080)
    .WithExternalHttpEndpoints()
    .WithEnvironment("Prodexa__MigrateOnStartup", "true")
    .WithEnvironment("Prodexa__InitializeAge", "true");

builder.AddViteApp("prodexa-client", "../Prodexa.Client")
    .WithReference(api)
    .WaitFor(api)
    .WithEnvironment("PRODEXA_API_URL", api.GetEndpoint("http"))
    .WithEndpoint("http", endpoint => endpoint.Port = 5081)
    .WithExternalHttpEndpoints();

builder.Build().Run();
