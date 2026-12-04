<script>
    import Import from "./components/Import.svelte";
    import Objects from "./components/Objects.svelte";

    let page = $state("import");
    let objectsOpened = $state(false);

    function navigate(target) {
        page = target;
        if (target === "objects") objectsOpened = true;
    }
</script>

<header class="topbar">
    <div class="brand"><span class="mark">P</span><strong>Prodexa</strong><span class="brand-detail">Manufacturing data platform</span></div>
    <nav aria-label="Workspace">
        <button class:active={page === "import"} aria-current={page === "import" ? "page" : undefined} onclick={() => navigate("import")}>Data import</button>
        <button class:active={page === "objects"} aria-current={page === "objects" ? "page" : undefined} onclick={() => navigate("objects")}>Objects &amp; graph</button>
        <a href="/swagger">API</a>
    </nav>
</header>
<main>
    <div class="workspace-section" hidden={page !== "import"}><Import/></div>
    {#if objectsOpened}<div class="workspace-section" hidden={page !== "objects"}><Objects/></div>{/if}
</main>
<footer>Prodexa · Local development workspace</footer>
