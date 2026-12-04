import test from "node:test";
import assert from "node:assert/strict";
import { readSourcePackage } from "../src/lib/mapping.mjs";
const example = JSON.parse(await readFile(new URL("../public/examples/piade-source.json", import.meta.url), "utf8"));
const [piadeEquipment, piadeDowntime] = example.mappings;
const matchesPiade = columns => ["equipment_ID","interval_start","end","alarm","type"].every(column => columns.includes(column));
import { readCsvSample } from "../src/lib/csv-sample.mjs";
import { readFile } from "node:fs/promises";

test("PIADE uses the existing CSV parser and precise mapping conversions", async () => {
    const file = new Blob(["interval_start,equipment_ID,alarm,type,start,end,elapsed,pi,po,speed\n2020-01-01 11:21:28.907000+00:00,s_1,A_000,scheduled_downtime,1577877688.907,1577877751.957,63050,59916598,59517799,0\n"]);
    const sample = await readCsvSample(file);
    assert.ok(matchesPiade(sample.columns));
    assert.equal(readSourcePackage(JSON.stringify(example)).source.id, "PIADE");
    assert.equal(sample.rows[0].end, "1577877751.957");
    assert.equal(piadeEquipment.sourceRecordIdColumn, "equipment_ID");
    assert.equal(piadeDowntime.fields.startAt.sourceFormat, "iso8601");
    assert.equal(piadeDowntime.fields.endAt.sourceFormat, "unix_seconds");
    assert.deepEqual(piadeDowntime.filters.type, ["downtime", "scheduled_downtime"]);
    assert.equal(piadeDowntime.fields.isPlanned.equals, "scheduled_downtime");
    assert.equal(matchesPiade(["equipment_ID"]), false);
});

test("optional original full PIADE file is sampled without uploading it", { skip: !process.env.PRODEXA_PIADE_FILE }, async () => {
    const bytes = await readFile(process.env.PRODEXA_PIADE_FILE);
    const sample = await readCsvSample(new Blob([bytes]));
    assert.ok(matchesPiade(sample.columns));
    assert.equal(sample.rows.length, 20);
});
