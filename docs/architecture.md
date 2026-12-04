# Architecture

## Purpose and boundaries

Prodexa is a prototype for storing and integrating heterogeneous manufacturing data and investigating its relationships. It is not a replacement for MES or ERP systems. The current analytical scenarios use relational manufacturing entities; the generic model supports additional object categories, directed relationships and typed observations without a schema change per category.

## Components

| Component | Responsibility |
| --- | --- |
| Prodexa.Client | Svelte workspace, CSV sampling, mapping configuration, catalog and reports |
| Prodexa.API | ASP.NET Core HTTP endpoints and module composition |
| Prodexa.Importing | Mapping validation, conversion, source identity, import history and persistence orchestration |
| Prodexa.Objects | Generic object read model, graph traversal and warehouse overview |
| Prodexa.Production / Equipment / Materials | Domain-specific analytical scenarios |
| Prodexa.Core | Domain records and contracts |
| Prodexa.Persistence | EF Core relational storage and Apache AGE projection |
| Prodexa.AppHost | Local development orchestration |

The browser sends requests through the Vite API proxy. PostgreSQL is the authoritative record store. Apache AGE represents canonical production objects and relations as a graph projection in the same database. The relational import and graph writes are coordinated transactionally for each import batch. See [graph storage](graph-storage.md).

## Import data flow

CSV header and sample → browser mapping editor → ordinary JSON mapping profiles → server preview → saved profiles → full CSV import → validated source records and domain records → PostgreSQL and applicable AGE projection.

The column-first editor is a presentation model. It compiles one profile per selected destination entity, preserving the existing server contract. A column may feed multiple destination fields; values absent from the file may be constant or generated. The server remains authoritative for conversions, record validation and reference resolution.

## Identity and provenance

A source namespace identifies an upstream system, not a canonical object. Source record identity and revision are recorded separately from the canonical identifier. Identical replay skips a previously accepted revision; conflicting payloads or duplicate canonical IDs are rejected. Cross-source identity is explicitly registered with ObjectAlias. The prototype does not infer matching entities automatically.

The import history records CSV execution attempts independently of source revisions. The preview is deliberately bounded to a small sample. Full imports commit in batches, and a multi-profile plan stops on failure rather than claiming global atomicity.

## Verification and deployment scope

Build and integration tests use the repository's CI configuration. The browser smoke scenario runs against the Aspire application. CI uses small representative CSV samples; this does not establish full-dataset performance. The deployment setup is intended for trusted local use, not a hardened multi-tenant service.
