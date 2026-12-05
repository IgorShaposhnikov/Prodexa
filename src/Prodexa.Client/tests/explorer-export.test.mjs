import { test } from "node:test";
import assert from "node:assert/strict";
import { csvPage } from "../src/lib/explorer-export.mjs";

test("CSV page preserves quoted fields, line breaks, nulls and numeric values", () => {
    assert.equal(csvPage(["id","comment","value"],[{id:"a",comment:'b,"c"\nd',value:-5},{id:"b",comment:null,value:false}]), '\uFEFF"id","comment","value"\r\n"a","b,""c""\nd","-5"\r\n"b","","false"\r\n');
});

test("CSV export neutralizes spreadsheet formulas in string cells", () => {
    assert.equal(csvPage(["value"],[{value:"=1+1"},{value:"  @SUM(A1)"},{value:"-10"}]), '\uFEFF"value"\r\n"\'=1+1"\r\n"\'  @SUM(A1)"\r\n"\'-10"\r\n');
});
