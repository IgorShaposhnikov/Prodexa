import { defineConfig } from "@playwright/test";

export default defineConfig({
    testDir: "./browser",
    use: { baseURL: process.env.PRODEXA_CLIENT_URL || "http://localhost:5081", headless: true },
    timeout: 60000
});
