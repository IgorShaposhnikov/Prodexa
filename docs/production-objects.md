# Generic production objects

The industry-independent model complements the existing relational manufacturing entities. It does not replace the three analytical use cases. A new industry-specific object category is represented by an `ObjectType` record, not a new C# class or a new database table.

## Model

| Target | Purpose |
| --- | --- |
| ObjectType | Defines a category such as a heat, billet, product or machine. |
| ProductionObject | Identifies an instance of a registered type. |
| RelationType | Defines the semantics of a directed relationship. |
| ObjectRelation | Connects two production objects from source to destination. |
| ParameterDefinition | Defines a scalar value kind and, for a number, an optional unit. |
| ObjectParameter | Records an observed value and timestamp, optionally in the context of a relationship. |
| ObjectAlias | Associates a source namespace and external identifier with a canonical object. |

Object IDs are canonical, stable and case-sensitive. An object may reference either an existing `Equipment` or `MaterialLot` record. Each such canonical record may be referenced by at most one production object, preserving the existing analytical data rather than copying it. Other canonical record kinds are outside this increment. Imports use either canonical IDs or explicitly registered external identities; automatic identity matching is not attempted.

Relationship types and parameter definitions are registered as data. An identical directed relationship (source, type, destination) may exist only once. Repeated process occurrences can be represented by separate operation objects. Cycles are not categorically forbidden: validity depends on the meaning of the relationship type. Parameter observations can identify a relationship whose source is the observed object.

Parameter values are typed: `Number` (decimal), `Text`, `Boolean`, or `DateTime` (an instant). Each observation must contain exactly one of `numberValue`, `textValue`, `booleanValue`, or `dateTimeValue`, matching its definition. The definition fixes the unit for numeric values; the importer does not convert measurement units automatically. New observations have distinct IDs and timestamps, preserving history. Foreign keys, unique constraints and check constraints enforce these invariants in PostgreSQL.

## Write through the import API

Use the existing `POST /api/import/records` endpoint to register types, objects, relationship types, links, parameter definitions and observations. These seven generic targets are also exposed by `GET /api/import/targets` and can be used with the existing CSV mapping workflow. Register referenced types and objects before importing dependent CSV files, or place related JSON records in one atomic batch. Source provenance and idempotent replay use the existing import rules.

A CSV mapping for coils with previously registered type `trace-coil` can use `target: "ProductionObject"` and field rules such as:

```json
{
  "id": { "column": "coil_no" },
  "typeId": { "constant": "trace-coil" },
  "name": { "column": "description" }
}
```

No industry-specific parser is required. An object can be referenced by a later relationship using the canonical identifier. Legacy manufacturing imports do not automatically create generic graph objects. Importing ProductionObject and ObjectRelation records projects their canonical IDs into AGE within the relational transaction. New revisions do not overwrite canonical objects; the current import contract is append-only with explicit references.

## Read through the API

| Endpoint | Result |
| --- | --- |
| GET /api/object-types | Registered object types |
| GET /api/relation-types | Registered relationship types |
| GET /api/parameter-definitions | Parameter definitions, kinds and units |
| GET /api/objects | Objects, with optional typeId and search |
| GET /api/objects/{id} | One object |
| GET /api/objects/{id}/relations | Incoming and outgoing relationships |
| GET /api/objects/{id}/parameters | History, newest first; optional parameterId |
| GET /api/object-aliases/resolve?sourceSystem=...&externalId=... | Canonical object identified by an external alias |
| GET /api/objects/{id}/aliases | Registered external identities for an object |
| GET /api/objects/{id}/graph | AGE neighborhood, depth 0–5, direction outgoing/incoming/both, edge limit 1–500 |

List endpoints accept offset (default 0) and limit (default 100, maximum 500). Unknown object IDs return 404. Search is a case-sensitive substring of the object ID or name. The catalog, direct relationships and parameter history are relational reads. The graph endpoint traverses AGE and resolves canonical metadata from PostgreSQL. See [graph storage](graph-storage.md) for the graph response and synchronization contract.

## Reproducible synthetic traceability example

Start the AppHost, then import the explicitly synthetic sample:

```powershell
curl.exe -X POST "http://localhost:5080/api/import/records" -H "Content-Type: application/json" --data-binary "@samples/traceability-demo.json"
curl.exe "http://localhost:5080/api/objects/TRACE-SHEET-01/graph?depth=2&direction=outgoing"
curl.exe "http://localhost:5080/api/objects/TRACE-BILLET-01/parameters"
```

On a fresh database, the sample imports 21 records. Repeating the same request skips all 21. It creates four generic objects (heat, billet, sheet and casting machine), three directed relationships and four parameter observations. The billet's temperature history contains 1150.5 and 1200.25 degrees Celsius in descending time order. The graph query reaches the sheet, billet, heat and casting machine via three directed edges. This is a controlled example, not an external industrial dataset.

## Cross-source identities

A canonical object may have several aliases. Each pair (sourceSystem, externalId) is unique and case-sensitive. The source namespace must identify the upstream identifier domain; qualify it by site or entity category if the upstream IDs are not globally unique. Alias registrations use the existing JSON or CSV importer with target ObjectAlias and fields id, sourceSystem, externalId and objectId. The alias ID is a stable identifier of the registration, not a new object ID. The batch sourceSystem describes the provenance of the registration; the alias sourceSystem describes the namespace of the referenced identifier and may differ.

Register aliases before dependent rows (or earlier in the same JSON batch). An alias is immutable: the system does not silently reassign or merge canonical objects. Conflicting registrations return HTTP 409; an unknown alias referenced during import returns HTTP 400. Within a source namespace, a different external identifier may reference the same canonical object.

For JSON, use the optional objectReferences dictionary on a source record. For example:

```json
{
  "recordType": "ObjectRelation",
  "sourceRecordId": "CROSS-REL-01",
  "sourceRevision": "1",
  "objectReferences": {
    "fromObjectId": "CROSS-MES",
    "toObjectId": "CROSS-MES"
  },
  "data": {
    "id": "CROSS-REL-01",
    "relationTypeId": "cross-processed",
    "fromObjectId": "B-007",
    "toObjectId": "M-04"
  }
}
```

For CSV, a field binding can opt into external resolution:

```json
"objectId": {
  "column": "lot_no",
  "referenceSourceSystem": "CROSS-ERP"
}
```

The supported reference fields are ObjectRelation.fromObjectId, ObjectRelation.toObjectId and ObjectParameter.objectId. Omit the binding to retain the original canonical-ID behavior. The browser editor exposes the same optional namespace input. Preview shows converted external values and the reference bindings; lookup occurs during import, not preview.

The source revision hash includes the original payload and explicit namespace bindings. Changing a reference namespace under an unchanged source revision is a conflict. Canonical foreign keys and graph edges contain only resolved internal IDs. Alias lookup does not create new objects or vertices.

### Reproducible example with two sources

The following files describe a synthetic billet identified as B-007 by MES and LOT-9001 by ERP. MES supplies the equipment link, and an ERP CSV supplies two measurements. The sources share a single canonical billet, CROSS-BILLET-01.

```powershell
curl.exe -X POST "http://localhost:5080/api/import/records" -H "Content-Type: application/json" --data-binary "@samples/cross-source-catalog.json"
curl.exe -X POST "http://localhost:5080/api/import/records" -H "Content-Type: application/json" --data-binary "@samples/cross-source-links.json"
curl.exe -X POST "http://localhost:5080/api/import/mappings" -H "Content-Type: application/json" --data-binary "@samples/cross-source-temperature-mapping.json"
curl.exe -X POST "http://localhost:5080/api/import/mappings/cross-erp-temperature-v1/import?datasetId=cross-temperature" -F "file=@samples/cross-source-temperature.csv"
```

If the profile already exists, reuse it without registering it again. Replaying the unchanged batches and CSV with the same dataset ID skips all previously imported source revisions.

```powershell
curl.exe "http://localhost:5080/api/object-aliases/resolve?sourceSystem=CROSS-ERP&externalId=LOT-9001"
curl.exe "http://localhost:5080/api/objects/CROSS-BILLET-01/aliases"
curl.exe "http://localhost:5080/api/objects/CROSS-BILLET-01/graph"
curl.exe "http://localhost:5080/api/objects/CROSS-BILLET-01/parameters"
```

Expected: one canonical billet for both aliases, two vertices connected by one relationship, and two temperature observations (1150.5 and 1200.25 degrees Celsius, newest first). The example verifies cross-source integration, not performance on real industrial datasets.
