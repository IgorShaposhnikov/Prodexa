import test from "node:test";
import assert from "node:assert/strict";
import { buildMapping, fieldState, signature } from "../src/lib/mapping.mjs";

const profile = { id: "test", name: "Test", sourceSystem: "MES", target: "ObjectParameter", sourceRevision: "1", sourceRecordIdColumn: "reading" };

test("preserves external namespaces, decimal text, generated IDs and timestamp rules", () => {
    const fields = [{ name: "id", convertTo: "string", required: true }, { name: "objectId", convertTo: "string", required: true }, { name: "numberValue", convertTo: "decimal" }, { name: "observedAt", convertTo: "datetime_utc" }];
    const bindings = {
        id: fieldState(fields[0], { generate: "stable_id" }),
        objectId: fieldState(fields[1], { column: "external", referenceSourceSystem: "ERP" }),
        numberValue: fieldState(fields[2], { constant: "1200.1234567890123456789" }),
        observedAt: fieldState(fields[3], { column: "epoch", sourceFormat: "unix_seconds" })
    };
    const result = buildMapping(profile, fields, bindings, [{ column: "kind", values: "a\nb" }], ["reading", "external", "epoch", "kind"], true, true);
    assert.equal(result.fields.id.generate, "stable_id");
    assert.equal(result.fields.objectId.referenceSourceSystem, "ERP");
    assert.equal(result.fields.numberValue.constant, "1200.1234567890123456789");
    assert.equal(result.fields.observedAt.sourceFormat, "unix_seconds");
    assert.deepEqual(result.filters.kind, ["a", "b"]);
    assert.equal(signature(result), signature(JSON.parse(JSON.stringify(result))));
});

test("missing required fields and missing columns fail validation", () => {
    const fields = [{ name: "objectId", convertTo: "string", required: true }];
    assert.throws(() => buildMapping(profile, fields, {}, [], ["reading"], true, true), /Required field/);
    assert.throws(() => buildMapping(profile, fields, { objectId: fieldState(fields[0], { column: "missing" }) }, [], ["reading"], true, true), /valid CSV column/);
});
