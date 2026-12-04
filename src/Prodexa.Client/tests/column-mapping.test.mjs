import test from "node:test";
import assert from "node:assert/strict";
import { compileColumns } from "../src/lib/column-mapping.mjs";

const targets = [
    { target:"Equipment", fields:[{name:"id",convertTo:"string",required:true}] },
    { target:"Downtime", fields:[{name:"id",convertTo:"string",required:true},{name:"equipmentId",convertTo:"string",required:true},{name:"endAt",convertTo:"datetime_utc",required:true}] }
];
const groups = {
    Equipment:{id:"eq",name:"Equipment",sourceRevision:"1",sourceRecordIdColumn:"machine",filters:[]},
    Downtime:{id:"dt",name:"Downtime",sourceRevision:"1",sourceRecordIdColumn:"",filters:[{column:"type",values:"downtime"}]}
};
const rows = [
    {column:"machine",mode:"column",target:"Equipment",field:"id"},
    {column:"machine",mode:"column",target:"Downtime",field:"equipmentId"},
    {column:"end",mode:"column",target:"Downtime",field:"endAt",sourceFormat:"unix_seconds"},
    {column:"",mode:"generate",target:"Downtime",field:"id"},
    {column:"type",mode:"column",target:"",field:""}
];
const columns = ["machine","end","type"];

test("one column can feed two entities, generated values and filters survive grouping", () => {
    const [equipment,downtime] = compileColumns(rows,groups,targets,columns,"MES");
    assert.equal(equipment.sourceRecordIdColumn,"machine");
    assert.equal(equipment.fields.id.column,"machine");
    assert.equal(downtime.fields.equipmentId.column,"machine");
    assert.equal(downtime.fields.id.generate,"stable_id");
    assert.equal(downtime.fields.endAt.sourceFormat,"unix_seconds");
    assert.deepEqual(downtime.filters.type,["downtime"]);
    assert.equal(downtime.sourceSystem,"MES");
});

test("incomplete, duplicate and invalid assignments are rejected", () => {
    assert.throws(()=>compileColumns(rows.filter(row=>row.field!=="equipmentId"),groups,targets,columns,"MES"),/Downtime: Required field equipmentId/);
    assert.throws(()=>compileColumns([...rows,rows[0]],groups,targets,columns,"MES"),/Duplicate destination/);
    assert.throws(()=>compileColumns(rows,groups,targets,columns,""),/source/);
    assert.throws(()=>compileColumns([{...rows[0],field:"unknown"}],groups,targets,columns,"MES"),/destination field/);
});

test("unmapped required own ID is generated, explicit equipment ID is preserved", () => {
    const [equipment,downtime] = compileColumns(rows.filter(row=>row.mode!=="generate"),groups,targets,columns,"MES");
    assert.equal(equipment.fields.id.column,"machine");
    assert.equal(downtime.fields.id.generate,"stable_id");
    assert.equal(downtime.fields.equipmentId.column,"machine");
});
