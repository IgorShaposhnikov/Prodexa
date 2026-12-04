import { defineConfig } from "@playwright/test";

export default defineConfig({
    testDir: "./browser",
    use: { baseURL: process.env.PRODEXA_CLIENT_URL || "http://localhost:5081", headless: true, trace: "retain-on-failure", screenshot: "only-on-failure" },
    reporter: [["list"], ["html", {open:"never"}]],
    timeout: 60000
});
