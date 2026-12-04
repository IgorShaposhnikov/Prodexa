# Graph storage

The final-defense branch adds Apache AGE 1.7.0 for PostgreSQL 17 using the official `apache/age:release_PG17_1.7.0` image. Existing relational entities, migrations, and analytical queries remain unchanged.

## Local development

Start the AppHost from the repository root:

```sh
dotnet run --project src/Prodexa.AppHost
```

The graph-enabled container uses a separate persistent volume, `prodexa-postgres-age`. The previous volume is not deleted or migrated automatically. Reimport the demonstration data into the new database using `python scripts/demo.py` after the API becomes available.

The AppHost enables both EF Core migrations and `Prodexa:InitializeAge` on startup. The latter installs AGE in the application database and creates the `prodexa` graph if it does not exist. Running the API independently does not initialize AGE unless explicitly enabled. The initialization role needs PostgreSQL privileges to install the extension and load its library; this setup is for trusted local development only.

## Verify AGE

Use a dedicated test database in a PostgreSQL 17 instance with AGE installed. For example:

```sh
docker run --rm -d --name prodexa-age-test -p 127.0.0.1:55432:5432 -e POSTGRES_USER=prodexa -e POSTGRES_PASSWORD=prodexa -e POSTGRES_DB=prodexa_test apache/age:release_PG17_1.7.0
```

Once PostgreSQL is ready, set the test connection string (PowerShell example):

```powershell
$env:PRODEXA_TEST_CONNECTION_STRING = "Host=localhost;Port=55432;Database=prodexa_test;Username=prodexa;Password=prodexa"
dotnet test src/tests/Prodexa.IntegrationTests/Prodexa.IntegrationTests.csproj --filter FullyQualifiedName~AgeDatabaseTests
```

Run the complete integration suite without the filter to check the existing relational functionality. The test database is disposable; stop the test container with `docker stop prodexa-age-test` when finished.

The AGE tests cover repeated initialization, graph visibility from another connection, a parameterized two-hop traversal, a missing endpoint, rollback of graph writes, and atomic rollback of a shared EF Core and AGE transaction. They do not yet verify production object synchronization or a public graph API.

## Storage boundary

- PostgreSQL remains the system of record for existing production, equipment, material, and source-provenance data.
- AGE will support traversals of production objects and their relationships.
- Each graph transaction must prepare its session with `AgeDatabase.PrepareSessionAsync`. The search path is transaction-local so relational commands outside the transaction keep their normal configuration.
- Cypher statements must use fixed query templates and bound values; do not accept raw Cypher from clients or interpolate user-supplied values into query text.
- Use the [generic object model](production-objects.md) as the canonical relational representation; establish synchronization before adding graph projections. A graph write must not independently commit if it belongs to a relational transaction.
- Generic object import and relational read endpoints are implemented. The AGE projection, graph traversal API and graph UI remain open.

References: [Apache AGE setup](https://age.apache.org/age-manual/master/intro/setup.html), [prepared statements](https://age.apache.org/age-manual/master/advanced/prepared_statements.html), [official Docker images](https://hub.docker.com/r/apache/age/tags).
