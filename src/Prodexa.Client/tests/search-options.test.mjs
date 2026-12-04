import test from "node:test";
import assert from "node:assert/strict";
import { searchOptions } from "../src/lib/search-options.mjs";

const options = [
    {value:"",label:"Not mapped"},
    {value:"Downtime",label:"Downtime"},
    {value:"Execution",label:"Execution"},
    {value:"MaterialDefinition",label:"MaterialDefinition"},
    {value:"Equipment",label:"Equipment"}
];
const values = query => searchOptions(options, query).map(option => option.value);

test("single letter matches only initial letters, alphabetically and case-insensitively", () => {
    assert.deepEqual(values("E"), ["Equipment","Execution"]);
    assert.deepEqual(values("d"), ["Downtime"]);
});

test("longer searches prioritize prefixes, then alphabetize substring matches", () => {
    assert.deepEqual(values("eq"), ["Equipment"]);
    assert.deepEqual(values("time"), ["Downtime"]);
    const matches = searchOptions([{value:"z",label:"ObjectType"},{value:"y",label:"TypeDefinition"},{value:"x",label:"TypeAlias"}], "type");
    assert.deepEqual(matches.map(option => option.label), ["TypeAlias","TypeDefinition","ObjectType"]);
});

test("blank search preserves configured order and searching does not mutate options", () => {
    assert.equal(searchOptions(options, " "), options);
    assert.deepEqual(values("zz"), []);
    assert.equal(options[2].value,"Execution");
});
