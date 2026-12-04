import test from "node:test";
import assert from "node:assert/strict";
import { readResponse } from "../src/lib/api.js";

test("server exceptions are not displayed in the workspace", async () => {
    const response = new Response("System.InvalidOperationException: sensitive request header", { status: 500 });
    await assert.rejects(() => readResponse(response), error => {
        assert.match(error.message, /Server error/);
        assert.doesNotMatch(error.message, /sensitive|Exception/);
        return true;
    });
});

test("validation details are retained", async () => {
    await assert.rejects(() => readResponse(new Response("Unknown CSV column.", { status: 400 })), /Unknown CSV column/);
});
