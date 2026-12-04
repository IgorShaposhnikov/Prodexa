import test from "node:test";
import assert from "node:assert/strict";
import { collectCsvValues } from "../src/lib/csv-values.mjs";

test("find categories after the 20-row preview and respect quoted fields", () => {
    const text = "id,type\r\n" + Array.from({length:25},(_,i)=>i+",idle\r\n").join("") + '26,"scheduled,downtime"\r\n27,"line\nbreak"\r\n28,\r\n';
    const result = collectCsvValues(text, 5);
    assert.deepEqual(result.type.values,["idle","scheduled,downtime","line\nbreak",""]);
    assert.equal(result.type.truncated,false);
    assert.equal(result.id.values.length,5);
    assert.equal(result.id.truncated,true);
});

test("long values are not retained and malformed records are reported", () => {
    assert.deepEqual(collectCsvValues("type\nlong\nshort\nx\n",100,2).type,{values:["x"],truncated:true});
    assert.throws(()=>collectCsvValues("a,b\n1\n"),/different column count/);
});
