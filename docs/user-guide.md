# User guide

## Start the workspace

Install the prerequisites in the [quick start](../README.md), start Docker and run:

```sh
dotnet run --project src/Prodexa.AppHost
```

Aspire starts the database, API and Svelte client. Open http://localhost:5081/. The Overview shows counts from the active database. A fresh database has zero records; the interface does not seed demonstration data automatically.

## Import a CSV

1. Open Data import and choose or drop a UTF-8 CSV with a header row. The browser reads the first 20 data rows locally.
2. Register or select the source namespace. Use the same source identifier for files from the same upstream system. A filename or column layout is not evidence of origin.
3. Set a stable dataset ID. Preserve it and the row order when replaying the same dataset.
4. In Column mapping, choose an entity and its field for each relevant header. Leave unused columns unmapped. The + button assigns another destination to the same column.
5. Configure additional values, conversions and filters when necessary. Required fields must all have assignments. The profile settings also specify how to identify source records.
6. Add to import plan, then review the execution order. Alternatively load an existing mapping JSON or select saved profiles.
7. Validate all sends the sample to the backend. It checks mapping rules and conversion of the sample, not every row or database reference. Review the converted records.
8. Import all saves unsaved profiles and runs each selected profile. An error stops later profiles. Earlier committed batches remain; consult Import history before retrying.

Saved profiles are immutable. To change a saved profile, copy it with a new ID. A new profile or dataset identifier is not a safe way to replay existing records: generated identities may change.

### PIADE example

The example source package contains two mappings, in dependency order:

| CSV column | Destination | Conversion |
| --- | --- | --- |
| equipment_ID | Equipment.id | String |
| equipment_ID | Downtime.equipmentId | String reference |
| interval_start | Downtime.startAt | Offset date/time |
| end | Downtime.endAt | Fractional Unix seconds |
| alarm | Downtime.reasonCode | String |
| type | Downtime.isPlanned | Equals scheduled_downtime |

Equipment uses equipment_ID as its source record ID so repeated equipment rows are skipped. Downtime uses generated stable IDs and filters type to downtime and scheduled_downtime. Other columns are intentionally unused by these two profiles.

For the defense dataset, use the provided [source package](../src/Prodexa.Client/public/examples/piade-source.json) and original dataset ID piade-full when replaying. Do not infer PIADE from column names alone. The sample does not prove that every row can be imported.

## Explore the warehouse

Overview groups accepted revisions by source and record type. Data model registers object types, relationship types and parameter definitions. Objects shows registered production objects, parameter observations, direct links and external identities. Graph explores bounded neighborhoods around a chosen production object. Use Analytics for production task, equipment downtime and material consumption calculations.

Equipment and Downtime alone support the downtime report, but do not create generic production objects or graph edges automatically. To demonstrate graph traceability use the [generic object example](production-objects.md).

## Current limitations

The prototype assumes a trusted local environment. Each selected mapping uploads the CSV separately; a whole import plan is not one transaction. Source IDs are user declarations, not authenticated upstream identities. History records per-profile attempts, not a stored copy of the uploaded file. A process interrupted before completion can leave an execution marked Running. See [CSV mapping](csv-mapping.md) and [graph storage](graph-storage.md) for the API contracts and limits.

### Mapping controls and validation

The mapping selectors support text search. Fields already assigned in another row remain visible but cannot be selected twice. The comparison and row-filter editors offer values from a local scan of the CSV. This scan retains at most 100 distinct values per column, each up to 512 characters; other values can be entered manually. The initial 20-row preview remains separate from this scan. It does not establish that every row can be converted or imported. Required string `id` fields without an explicit assignment receive `stable_id`; references to other entities still need an explicit mapping. For PIADE, apply the `type` filter only to Downtime, not Equipment, and use `equipment_ID` as the Equipment source record ID column. Keep the Equipment profile before Downtime in the execution plan.

Select multiple allowed values in the same row filter, not in separate filters for the same column. A blank CSV value is shown only when explicitly selected from the available CSV values; an unselected control does not add a filter value. Adding column assignments to the plan retains the assignments. Update import plan replaces the unsaved profiles previously created by that editor; saved profiles remain immutable. The plan is scrolled into view after adding mappings.
