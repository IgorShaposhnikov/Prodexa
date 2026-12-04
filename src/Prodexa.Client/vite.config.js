import { defineConfig } from "vite";
import { svelte } from "@sveltejs/vite-plugin-svelte";
import tailwindcss from "@tailwindcss/vite";

const api = process.env.PRODEXA_API_URL || "http://localhost:5080";

export default defineConfig({
    plugins: [svelte(), tailwindcss()],
    server: {
        host: "127.0.0.1",
        port: Number(process.env.PORT || 5173),
        strictPort: true,
        proxy: { "/api": api, "/swagger": api, "/openapi": api }
    }
});
