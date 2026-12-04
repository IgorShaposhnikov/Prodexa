# Configurable CSV imports

Prodexa can map columns from an arbitrary CSV into a supported manufacturing model without writing a new C# parser for each source. Mapping profiles are JSON documents saved in PostgreSQL.

## CSV mapping workspace

Start the AppHost and open http://localhost:5081/. In Data import, choose or drop a CSV first, then register or select its source. The file is read locally and remains selected when you switch sources or load a mapping package. The sample opens automatically; if no sources are registered, the first-source form opens instead of an empty selector. A source display name is optional and defaults to its ID. The source ID is the upstream identity namespace; it is not inferred from the filename. Existing namespaces from saved mappings and accepted source records are listed alongside explicit registrations.

The Column mapping panel lists each CSV header with an example value. Select an entity and then one of its fields; unused columns can remain unmapped. Add another destination with + if one column serves several entities. Additional rows can provide a constant or generated ID. Per-entity settings define the profile ID, source revision, source record ID column and row filters. The client groups assignments into one ordinary mapping profile per target entity; use the individual editor for multiple distinct profiles targeting the same entity. Add to import plan checks missing required fields and duplicate destinations before creating drafts. Select or create mapping profiles for that source. Use the separate Visual editor or JSON editor to configure one mapping, or Load mapping JSON to paste/upload a single mapping, an array of mappings, or a source package. A package contains `source: { id, name }` and an ordered `mappings` array. Each mapping must have the same sourceSystem. Profiles can be exported individually. Saved profiles are immutable; use Copy / edit with a new ID for changes.

Select the mappings to execute and arrange them in dependency order. Validate all previews the first 20 consecutive rows without database writes. Import all validates the sample, saves drafts, and uploads the CSV once per selected profile in order. The first failed profile stops the plan; earlier committed batches remain. Use the original profile IDs, dataset ID and row order to replay the same dataset. The preview does not validate the entire file. The 75 MB file limit and 128 KiB preview limit are unchanged.

Import history records one server-side execution per CSV profile, including replays and failures. Failed attempts have unknown counts, since earlier batches may have committed. A process interrupted before recording its result can remain Running. Older uploads are not reconstructed as import jobs.

## PIADE file from the intermediate defense

In Data import, choose raw_data.csv, then use Load example source package, inspect the JSON and select Load profiles. This registers PIADE if necessary and adds the two ordinary profiles to the import plan; it does not import data. Alternatively load [the package](../src/Prodexa.Client/public/examples/piade-source.json) via Load mapping JSON. Set the dataset ID to piade-full when replaying the defense dataset, then choose Validate all and Import all. Equipment must run before Downtime. The package uses the same piade-equipment-v1 and piade-downtime-v2 identifiers, offset timestamps, fractional Unix seconds and filters for both downtime categories. No source is inferred from the CSV.

The full original file is not committed. Browser CI uses a small representative excerpt; full-file import performance is not established by this test.

## Browser and API workflow

Start the development AppHost with `dotnet run --project src/Prodexa.AppHost`, then open **http://localhost:5080/swagger** to test the HTTP endpoints.

1. **Browser only:** use the File API and a CSV parser to read column headers and the first 10–20 rows locally. The file is not uploaded during configuration.
2. `GET /api/import/sources` lists namespaces; `POST /api/import/sources` registers one, and `GET /api/import/sources/history?sourceSystem=PIADE` lists recent CSV executions. `GET /api/import/targets` — list supported Prodexa models, fields, required flags, conversion types and enum values.
3. **Browser only:** let the user bind columns to target fields and assemble the mapping JSON. The target property name is the key; `column` is the source CSV header.
4. `POST /api/import/mappings/preview` — send the **unsaved mapping** and up to 20 locally parsed rows as JSON to validate conversion using the real backend engine. It does not write to PostgreSQL.
5. `POST /api/import/mappings` — validate and save the completed profile in PostgreSQL. `GET /api/import/mappings` and `GET /api/import/mappings/{id}` load existing definitions.
6. `POST /api/import/mappings/{id}/import?datasetId=packaging-2020` — upload the full CSV as multipart/form-data field `file` to populate the database. This endpoint has a 75 MB file limit.

The old server-side `POST /api/import/csv/inspect` endpoint has been **removed**. Reading a header and showing original sample rows is the web client's responsibility; the API never needs the entire file to build a mapping.

### Preview request (JSON)

The preview endpoint accepts a mapping definition even **before** it has been saved. For example:

```json
{
  "mapping": {
    "id": "equipment-from-csv",
    "name": "Import machine identifiers",
    "sourceSystem": "MES",
    "target": "Equipment",
    "fields": {
      "id": { "column": "machine_id" }
    }
  },
  "datasetId": "mes-2026-11",
  "rows": [
    { "machine_id": "EQ-01" },
    { "machine_id": "EQ-02" }
  ]
}
```

The server returns `rowsScanned`, `filteredRows` and `records` with converted data. For fields with an external identity binding, the preview includes `objectReferences` and the original converted external identifier; the canonical lookup is performed during import. The sample must contain **1–20 rows**, and the request body is capped at **128 KiB**. The client should submit the **first consecutive data rows** if it wants row-number-derived preview IDs to match IDs created when the complete file is imported. A preview does not validate unseen rows.

## JSON mapping format

The example in [piade-downtime-mapping.json](../samples/piade-downtime-mapping.json) uses a single mapping for all machine downtime events:

```json
{
  "id": "piade-downtime-v1",
  "name": "PIADE machine downtime",
  "sourceSystem": "PIADE",
  "target": "Downtime",
  "sourceRevision": "1",
  "filters": {
    "type": [
      "downtime",
      "scheduled_downtime"
    ]
  },
  "fields": {
    "id": {
      "generate": "stable_id"
    },
    "equipmentId": {
      "column": "equipment_ID"
    },
    "startAt": {
      "column": "interval_start",
      "convertTo": "datetime_utc",
      "sourceFormat": "iso8601"
    },
    "endAt": {
      "column": "end",
      "convertTo": "datetime_utc",
      "sourceFormat": "unix_seconds"
    },
    "reasonCode": {
      "column": "alarm"
    },
    "isPlanned": {
      "column": "type",
      "equals": "scheduled_downtime",
      "convertTo": "boolean"
    }
  }
}
```

PIADE timestamps in `interval_start` carry an explicit UTC offset; `end` contains Unix seconds, including fractional seconds. The profile preserves that timestamp precision.

The keys under `fields` are properties of the **target Prodexa model**. Thus `startAt` binds to `Downtime.StartAt`, while `column: "interval_start"` names the original CSV header. No separate `binding` field is required.

Supported field expressions:

- `column` — read a CSV column.
- `constant` — supply a constant string, number, boolean, or null.
- `generate: "stable_id"` — make a stable identifier using source system, profile, dataset ID and source row position.
- `convertTo` — explicit target type: `string`, `boolean`, `integer`, `decimal`, `enum`, or `datetime_utc`. It must match the destination property's type; otherwise it is inferred.
- `equals` — only for boolean destination fields. The result is `true` when the CSV string exactly matches the given value.
- `sourceFormat` — for timestamps only: `iso8601` (must include UTC offset), `utc_naive` (treat a timestamp without an offset as UTC), `unix_seconds`, or `unix_milliseconds`.
- `referenceSourceSystem` — optional external object namespace for ObjectRelation.fromObjectId, ObjectRelation.toObjectId or ObjectParameter.objectId. The supplied string is looked up through an existing ObjectAlias during import. An unknown alias fails the current batch. See [cross-source identities](production-objects.md#cross-source-identities).
- `filters` — include only rows whose values appear in the configured allowed list.

Only one of `column`, `constant` or `generate` may be used per target field. All required fields must be mapped. Columns are case-sensitive. Invalid values, columns, target fields and enum names produce HTTP 400.

## Creating the referenced equipment

Importing `Downtime` requires the referenced equipment to exist. You can use another mapping profile for the **same CSV** to create the equipment first:

```json
{
  "id": "piade-equipment-v1",
  "name": "PIADE equipment",
  "sourceSystem": "PIADE",
  "target": "Equipment",
  "sourceRecordIdColumn": "equipment_ID",
  "sourceRevision": "1",
  "fields": {
    "id": {
      "column": "equipment_ID"
    }
  }
}
```

Importing this profile will skip identical repeated `equipment_ID` values through `sourceRecordIdColumn`. Then import the downtime profile with the same CSV. The underlying source revisions remain separate because record types are part of the provenance key.

## Idempotency and large files

The API derives a deterministic source ID from the `datasetId` and row position when `sourceRecordIdColumn` is omitted. Supply **the same datasetId** when replaying the same file. The first import persists `SourceRecord` entries. Replaying identical data skips previously imported records, while changing their content under the same source revision causes an HTTP 409 conflict. For row-number-based IDs, inserting or reordering source rows changes their identity; use a stable source ID column when available.

Large imports are processed in batches of 500 mapped rows. **Each batch commits independently.** If a late row fails validation, earlier batches remain committed; correct the data and retry the same dataset ID to safely skip already stored rows. The client-selected preview checks at most 20 rows and therefore does not guarantee validation of the entire file.

The importer does not infer missing production orders, downtime classifications or material norms. It only converts values explicitly supplied by the CSV and mapping definition.

## UI architecture

The built-in web client implements the editor without transmitting the source CSV until the final import:

- Read and display the CSV header and sample using a client-side CSV parser (including quoted fields and encoding considerations).
- Ask `GET /api/import/targets` for available destination properties.
- Let the user select source columns, constants, generated IDs, type conversions and filters.
- Assemble the JSON mapping in the browser and submit it with up to 20 sample rows to `POST /api/import/mappings/preview`.
- Save the mapping with `POST /api/import/mappings`; only upload the complete file to `POST /api/import/mappings/{id}/import` when the user explicitly starts importing.
- For large CSV files, parse or sample in a Web Worker to keep the browser responsive.

Swagger provides manual HTTP forms for development and testing alongside the browser workspace. Swagger UI is enabled only in the development environment. The import API currently has no authentication, so it should not be exposed to untrusted networks.

### Mapping controls and validation

The mapping selectors support text search. Fields already assigned in another row remain visible but cannot be selected twice. The comparison and row-filter editors offer values from a local scan of the CSV. This scan retains at most 100 distinct values per column, each up to 512 characters; other values can be entered manually. The initial 20-row preview remains separate from this scan. It does not establish that every row can be converted or imported. Required string `id` fields without an explicit assignment receive `stable_id`; references to other entities still need an explicit mapping. For PIADE, apply the `type` filter only to Downtime, not Equipment, and use `equipment_ID` as the Equipment source record ID column. Keep the Equipment profile before Downtime in the execution plan.
