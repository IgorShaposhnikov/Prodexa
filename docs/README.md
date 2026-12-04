# Documentation

Prodexa currently runs as an ASP.NET Core modular monolith with PostgreSQL, EF Core migrations and local .NET Aspire orchestration. It implements three analytical scenarios, JSON/CSV ingestion, declarative CSV mapping, source provenance and idempotent replay. The Svelte browser workspace and Swagger provide access to the import API.

- [Quick start and reproducible scenarios](../README.md)
- [User guide: import, exploration and analytics](user-guide.md)
- [System architecture and design decisions](architecture.md)
- [Import formats and constraints](importing.md)
- [CSV mapping profiles and browser workflow](csv-mapping.md)
- [Apache AGE setup and graph integration checks](graph-storage.md)
- [Generic production objects, imports and traceability example](production-objects.md)

The implemented relational model supports the current analytical scenarios. The generic object model, typed parameter history, directed relationships, explicit external identities and import/read APIs are implemented. Apache AGE is initialized at startup, existing objects are reconciled, and new objects and relationships are projected atomically with relational imports. The public graph endpoint supports bounded traversal; the client displays interactive graph neighborhoods. The current prototype is intended for a trusted development environment.
