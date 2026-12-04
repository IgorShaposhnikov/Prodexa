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

Object IDs are canonical, stable and case-sensitive. An object may reference either an existing `Equipment` or `MaterialLot` record. Each such canonical record may be referenced by at most one production object, preserving the existing analytical data rather than copying it. Other canonical record kinds and automatic cross-source identity resolution are outside this increment. Imports must explicitly use the intended IDs.

Relationship types and parameter definitions are registered as data. An identical directed relationship (source, type, destination) may exist only once. Repeated process occurrences can be represented by separate operation objects. Cycles are not categorically forbidden: validity depends on the meaning of the relationship type. Parameter observations can identify a relationship whose source is the observed object.

Parameter values are typed: `Number` (decimal), `Text`, `Boolean`, or `DateTime` (an instant). Each observation must contain exactly one of `numberValue`, `textValue`, `booleanValue`, or `dateTimeValue`, matching its definition. The definition fixes the unit for numeric values; the importer does not convert measurement units automatically. New observations have distinct IDs and timestamps, preserving history. Foreign keys, unique constraints and check constraints enforce these invariants in PostgreSQL.

## Write through the import API

Use the existing `POST /api/import/records` endpoint to register types, objects, relationship types, links, parameter definitions and observations. The six new targets are also exposed by `GET /api/import/targets` and can be used with the existing CSV mapping workflow. Register referenced types and objects before importing dependent CSV files, or place related JSON records in one atomic batch. Source provenance and idempotent replay use the existing import rules.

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
