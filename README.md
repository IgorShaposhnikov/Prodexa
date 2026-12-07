# Prodexa

An open-source manufacturing data platform built with .NET 10, ASP.NET Core, EF Core and PostgreSQL.

Prodexa imports interconnected production records with source provenance and analyzes three manufacturing scenarios: overdue production, overlapping equipment downtime, and material consumption against versioned norms.

## Run the demo

Requires a .NET 10 or newer SDK, the .NET 10 runtime, Docker (running), Node.js 22.12+ or 24 with npm, and Python 3 for the demo verification script. The application targets `net10.0`; `global.json` prefers a 10.x SDK if present but allows a newer installed SDK (for example, 11.0.100) to build it.

On the first setup, restore repository tools and configure the local PostgreSQL password from the repository root:

```sh
dotnet tool restore
python3 scripts/configure-postgres.py
```

Then start Aspire (on subsequent launches, no configuration command is needed):

```sh
dotnet tool run aspire run --apphost src/Prodexa.AppHost/Prodexa.AppHost.csproj --environment Development
```

The AppHost uses the explicit secret `Parameters:postgres-password`. The repository pins Aspire CLI 17.0.0 in its .NET tool manifest, matching the AppHost packages. Both the configuration script and the launch command use this local tool, independently of any global Aspire CLI. The configuration script synchronizes the Aspire Development secret store and .NET User Secrets. Do not launch using an older global Aspire CLI. If a previously initialized volume reports password authentication failures, stop Aspire completely and run the configuration script again. It reuses the saved secret (or generates one if missing), starts an isolated temporary PostgreSQL container, and checks normal TCP authentication. On a mismatch it uses a container-local temporary peer authentication configuration to reset the postgres role, then verifies TCP authentication in a fresh container with the original configuration. The data volume and its pg_hba.conf are not removed or overwritten. No host ports are published during recovery. The script refuses to operate while another running container uses the volume. Start Aspire again after successful recovery. On Windows use `python scripts/configure-postgres.py` if Python is installed as `python`.

Aspire starts PostgreSQL 17 with Apache AGE 1.7.0, the modular API at `http://localhost:5080`, and the Svelte client at `http://localhost:5081`. Aspire manages npm installation and the Vite process. The development AppHost enables EF Core migrations on startup; running the API independently does not automatically migrate the database. A dedicated persistent Docker volume (`prodexa-postgres-age`) keeps local data between runs. The previous relational-only volume is left untouched.

Open [http://localhost:5081/](http://localhost:5081/) for the CSV mapping workspace and object explorer. Select a local CSV, choose a target model, configure or load a profile, preview the sample, save the profile and import the file. The browser reads the first 20 rows locally; the full file is sent only when Import CSV is selected. Swagger remains available at [http://localhost:5080/swagger](http://localhost:5080/swagger).

In another terminal, import the example dataset and verify all three scenarios:

```sh
python3 scripts/demo.py --url http://localhost:5080
```

The script loads `samples/demo-batch.json`, checks idempotent replay, and verifies the reports for **2026-11-01 12:00 (+05:00)**:

| Scenario | Expected result |
| --- | --- |
| UC01 — Production task J-01 | 60 accepted, 40 remaining, 120 minutes overdue |
| UC02 — Equipment EQ-01 | 60 minutes unplanned downtime, 75% availability |
| UC03 — Task J-02 / MAT-A | 115 kg consumed − 5 kg returned = 110 kg; +10 kg (+10%) against the norm |

Running the script again is safe: unchanged source revisions are skipped. To use another API address, supply `--url`.

**Note:** The API has no authentication yet. Run the demo only in a trusted local development environment.

## Architecture

`Prodexa.API` hosts an ASP.NET Core modular monolith. Production, Equipment, Materials, Objects and Importing are independently registered modules with their own controllers and services. `Prodexa.Core` contains manufacturing models; `Prodexa.Persistence` handles EF Core mappings and PostgreSQL migrations. `Prodexa.AppHost` orchestrates the API and its development database.

## Development

```sh
dotnet restore src/Prodexa.slnx
dotnet build src/Prodexa.slnx --configuration Release
dotnet test src/tests/Prodexa.Tests/Prodexa.Tests.csproj
```

Integration tests require `PRODEXA_TEST_CONNECTION_STRING` pointing to a dedicated PostgreSQL 17 database with Apache AGE installed. GitHub Actions supplies it automatically. See [graph storage setup](docs/graph-storage.md) for the local verification commands.

See [import formats](docs/importing.md) for the supported JSON and CSV schemas, and [configurable CSV mapping](docs/csv-mapping.md) to discover target fields, save source-specific mapping profiles, preview conversions and import arbitrary CSV columns using Swagger UI.

The equipment report exposes total, planned and unplanned downtime separately. Each duration is the union of the relevant intervals clipped to the reporting window. Planned and unplanned durations can overlap, so their sum may exceed total downtime. Availability is the fraction of the full reporting window not covered by any recorded downtime; it is not an OEE metric or a measure of scheduled production time.

The [generic production object model](docs/production-objects.md) supports data-defined types, directed relationships, typed parameter observations, JSON/CSV imports and read endpoints. Objects and relationships are projected into Apache AGE in the same transaction as their relational records. The graph API provides bounded multi-hop traversal with direction and edge limits. Startup reconciles objects imported before graph projection was introduced. The existing manufacturing scenarios continue to use relational PostgreSQL storage. Explicit external identities allow relations and observations from different sources to refer to one canonical object. See the [cross-source example](docs/production-objects.md#cross-source-identities) for JSON/CSV imports and alias lookup.

## Client

`src/Prodexa.Client` uses Svelte 5, Tailwind CSS 4 and Bits UI 2. The compact workspace uses a graphite/teal theme, context sidebars and real warehouse statistics. Data import is organized by registered source, with an ordered multi-profile plan, visual/JSON editing and persisted CSV execution history. The PIADE example is an ordinary downloadable source package. Overview, data model, data import, object explorer and analytics share one application; no separate manual client launch is needed. The AppHost provides the API endpoint to Vite's development proxy. Run `npm test` and `npm run build` from the client directory for independent checks. The client build emits `dist`; a production deployment configuration is separate from the local Aspire development setup.
