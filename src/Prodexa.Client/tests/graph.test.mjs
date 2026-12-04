import test from "node:test";
import assert from "node:assert/strict";
import { layout } from "../src/lib/graph.mjs";
import { observationValue, url } from "../src/lib/api.js";

test("graph layout retains vertices, cycles, self-loops and parallel links", () => {
    const graph = {
        rootId: "A",
        objects: ["A", "B", "C"].map(id => ({ id, name: id })),
        relations: [
            { id: "1", fromObjectId: "A", toObjectId: "B" },
            { id: "2", fromObjectId: "B", toObjectId: "A" },
            { id: "3", fromObjectId: "B", toObjectId: "C" },
            { id: "4", fromObjectId: "C", toObjectId: "C" },
            { id: "5", fromObjectId: "A", toObjectId: "B" }
        ]
    };
    const result = layout(graph);
    assert.equal(result.nodes.length, 3);
    assert.equal(result.edges.length, 5);
    assert.deepEqual(result.edges.map(item => item.id), ["1", "2", "3", "4", "5"]);
    assert.ok(result.nodes.find(item => item.id === "A").y < result.nodes.find(item => item.id === "C").y);
    assert.ok(result.edges.find(item => item.id === "4").path.includes(" C "));
});

test("isolated root is visible", () => {
    const result = layout({ rootId: "A", objects: [{ id: "A", name: "A" }], relations: [] });
    assert.equal(result.nodes.length, 1);
    assert.equal(result.edges.length, 0);
});

test("false, zero and empty text remain valid parameter values", () => {
    assert.equal(observationValue({ booleanValue: false }), false);
    assert.equal(observationValue({ numberValue: 0 }), 0);
    assert.equal(observationValue({ textValue: "" }), "");
});

test("external identifiers are encoded without altering their meaning", () => {
    const path = url("/object-aliases/resolve", { sourceSystem: "MES & ERP", externalId: "A+ B", offset: 0 });
    const params = new URL(path, "http://localhost").searchParams;
    assert.equal(params.get("sourceSystem"), "MES & ERP");
    assert.equal(params.get("externalId"), "A+ B");
    assert.equal(params.get("offset"), "0");
});
