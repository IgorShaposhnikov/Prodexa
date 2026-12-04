import test from "node:test";
import assert from "node:assert/strict";
import { buildMapping, fieldState, signature, normalizeMapping, readSourcePackage, parseMappingJson } from "../src/lib/mapping.mjs";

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


test("source packages retain mapping order and require explicit matching namespace", () => {
    const item = { id:"eq",name:"Equipment",target:"Equipment",sourceSystem:"MES",fields:{id:{column:"machine"}} };
    const targets = [{target:"Equipment",fields:[{name:"id",convertTo:"string",required:true}]}];
    const pkg = readSourcePackage(JSON.stringify({source:{id:"MES",name:"MES"},mappings:[item]}));
    assert.equal(pkg.source.id, "MES");
    assert.equal(normalizeMapping(pkg.mappings[0],targets,"MES",["machine"],true).fields.id.column, "machine");
    assert.throws(() => normalizeMapping(item,targets,"ERP"), /does not match/);
    assert.throws(() => normalizeMapping({...item,fields:{id:{column:"machine",unexpected:true}}},targets,"MES"), /Unknown field property/);
});

test("JSON constants retain decimal precision and round-trip through the editor", () => {
    const item = parseMappingJson('{"id":"p","name":"P","sourceSystem":"MES","target":"ObjectParameter","fields":{"numberValue":{"constant":1234.1234567890123456789}}}');
    assert.equal(item.fields.numberValue.constant,"1234.1234567890123456789");
    const targets = [{target:"ObjectParameter",fields:[{name:"numberValue",convertTo:"decimal",required:true}]}];
    assert.equal(normalizeMapping(item,targets,"MES").fields.numberValue.constant,"1234.1234567890123456789");
});

test("empty comparisons and empty filter values are not lost", () => {
    const item = {id:"p",name:"P",sourceSystem:"MES",target:"Downtime",fields:{isPlanned:{column:"type",equals:""}},filters:{type:["","downtime"]}};
    const targets = [{target:"Downtime",fields:[{name:"isPlanned",convertTo:"boolean",required:true}]}];
    const mapped = normalizeMapping(item,targets,"MES",["type"],true);
    assert.equal(mapped.fields.isPlanned.equals,"");
    assert.deepEqual(mapped.filters.type,["","downtime"]);
});
