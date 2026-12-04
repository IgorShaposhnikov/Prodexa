# Graph storage

The application uses Apache AGE 1.7.0 for PostgreSQL 17 using the official `apache/age:release_PG17_1.7.0` image. The existing analytical scenarios continue to use relational PostgreSQL. The generic production objects and relationships additionally have an AGE projection.

## Local development

Start the AppHost from the repository root:

```sh
dotnet run --project src/Prodexa.AppHost
```

The graph-enabled container uses a separate persistent volume, `prodexa-postgres-age`. The previous volume is not deleted or migrated automatically. Reimport the demonstration data into the new database using `python scripts/demo.py` after the API becomes available.

The AppHost enables both EF Core migrations and `Prodexa:InitializeAge` on startup. The latter installs AGE in the application database, creates the `prodexa` graph and its labels if needed, and reconciles existing production objects and relationships. Running the API independently does not initialize AGE unless explicitly enabled. The initialization role needs PostgreSQL privileges to install the extension and load its library; this setup is for trusted local development only.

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

The AGE tests cover repeated initialization, graph visibility from another connection, a parameterized two-hop traversal, a missing endpoint, rollback of graph writes, and atomic rollback of a shared EF Core and AGE transaction. The object integration tests additionally cover projection, public graph traversal, replay and reconciliation, and atomic rollback when a graph endpoint is missing.

## Storage boundary

PostgreSQL is the system of record. AGE stores the canonical object ID as a property of each `ProductionObject` vertex and the canonical relation ID as a property of each directed `OBJECT_RELATION` edge. Types, names, references, measurement history and source provenance remain in the relational model. Existing equipment, downtime and material records do not automatically create graph objects.

An import batch containing new production objects or relationships acquires a transaction-scoped advisory lock, saves the canonical relational records, projects new vertices before edges, and commits once. Projection uses prepared Cypher with bound agtype maps and verifies the returned IDs. Missing endpoints or duplicate projection results fail the transaction. Replaying an unchanged import does not insert graph records. Imports without new generic objects or relationships do not issue graph queries.

Startup acquires the same lock and reconciles all existing canonical vertices and edges in batches of 500, using idempotent MERGE. This upgrades existing graph-enabled databases without deleting the volume or reimporting data. The model is append-only; startup reconciliation fills missing projections but is not a general-purpose repair tool for out-of-band graph edits, extra records or deletions. Do not write directly to the graph or bypass the importer for production data.

Each graph transaction prepares its session with `AgeDatabase.PrepareSessionAsync`. The search path is transaction-local. Cypher statements use fixed templates and bound values; callers cannot submit Cypher text.

## Traversal

```http
GET /api/objects/TRACE-SHEET-01/graph?depth=2&direction=outgoing&limit=500
```

The service reads one level of AGE edges at a time, visits each object once, and returns the traversed edges in their original orientation. It resolves the object and relationship IDs in the relational model within the same repeatable-read transaction. This is a bounded neighborhood, not an induced subgraph or a list of every possible path.

Depth defaults to 2 and accepts 0 through 5; direction defaults to both and accepts outgoing, incoming or both. The edge budget defaults to 500 and accepts 1 through 500. The root is always included, so there can be up to 501 objects. When the edge budget prevents further traversal, `truncated` is true. A nonexistent root returns 404; invalid bounds return 400. A detected projection inconsistency is a server error rather than a misleading empty graph.

A standalone API deployment must initialize AGE after migrations before importing generic objects or using graph endpoints. Set `Prodexa:InitializeAge` explicitly on the initialization process or provision the graph beforehand. The existing local setup is not suitable for public access without authentication.

External aliases are resolved to canonical object IDs before projection; aliases themselves are stored only in the relational model. The client displays graph neighborhoods; graph performance testing on large external datasets remains open.

References: [Apache AGE setup](https://age.apache.org/age-manual/master/intro/setup.html), [prepared statements](https://age.apache.org/age-manual/master/advanced/prepared_statements.html), [official Docker images](https://hub.docker.com/r/apache/age/tags).

## Browser exploration

Open Graph in the client at http://localhost:5081/. Search or filter the object catalog, select a root object and set depth, direction and edge limit. The graph endpoint returns a bounded directed neighborhood; selecting a vertex makes it the new root. Zoom controls change presentation only. The relationship table lists each returned edge, including parallel edges. A truncated result is not the complete graph. The Objects workspace separately exposes parameter history, direct links and external IDs. Legacy Equipment and Downtime records are not automatically converted into graph vertices; register ProductionObject and ObjectRelation records to explore their relationships.
