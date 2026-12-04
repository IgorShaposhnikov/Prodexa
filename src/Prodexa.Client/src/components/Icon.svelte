<script>
    let { name } = $props();
    const paths = {
        database: "M4 6c0-2 3.6-4 8-4s8 2 8 4-3.6 4-8 4-8-2-8-4ZM4 6v6c0 2 3.6 4 8 4s8-2 8-4V6M4 12v6c0 2 3.6 4 8 4s8-2 8-4v-6",
        overview: "M3 3h8v8H3zM14 3h7v5h-7zM3 14h8v7H3zM14 11h7v10h-7z",
        objects: "m12 2 9 5v10l-9 5-9-5V7l9-5Zm-9 5 9 5 9-5m-9 5v10",
        graph: "M6 3h4v4H6zM14 17h4v4h-4zM3 17h4v4H3zM17 3h4v4h-4zM8 7v5m11-5v5H5v5m11-5v5",
        model: "m12 3 10 5-10 5L2 8l10-5ZM2 12l10 5 10-5M2 16l10 5 10-5",
        import: "M12 16V3m-5 5 5-5 5 5M4 15v6h16v-6",
        analytics: "M3 3v18h18M7 16v-4m5 4V7m5 9v-7",
        external: "M13 5h6v6m0-6-9 9m7-1v6H5V7h6",
        settings: "M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8Zm0-5v3m0 12v3M3 12h3m12 0h3M5.6 5.6l2.1 2.1m8.6 8.6 2.1 2.1M5.6 18.4l2.1-2.1m8.6-8.6 2.1-2.1",
        check: "m5 12 4 4 10-10"
    };
</script>
<svg viewBox="0 0 24 24" width="17" height="17" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d={paths[name] || paths.objects}/></svg>
