import test from "node:test";
import assert from "node:assert/strict";
import { catalogOptions } from "../src/lib/catalog-options.mjs";

test("catalog options sort names and distinguish duplicate labels without changing IDs", () => {
    const items = [
        { id: "trace-billet", name: "Billet" },
        { id: "machine", name: "Machine" },
        { id: "cross-billet", name: "Billet" },
        { id: "heat", name: "Heat" }
    ];

    assert.deepEqual(catalogOptions(items), [
        { value: "cross-billet", label: "Billet (cross-billet)" },
        { value: "trace-billet", label: "Billet (trace-billet)" },
        { value: "heat", label: "Heat" },
        { value: "machine", label: "Machine" }
    ]);
    assert.equal(items[0].id, "trace-billet");
});

test("catalog options handle empty catalogs and case-insensitive collisions", () => {
    assert.deepEqual(catalogOptions([]), []);
    assert.deepEqual(catalogOptions([{id:"a",name:"Temperature"},{id:"b",name:"temperature"}]), [
        {value:"a",label:"Temperature (a)"},
        {value:"b",label:"temperature (b)"}
    ]);
});
