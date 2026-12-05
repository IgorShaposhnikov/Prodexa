<script>
    import Import from "./components/Import.svelte";
    import Objects from "./components/Objects.svelte";
    import Overview from "./components/Overview.svelte";
    import DataModel from "./components/DataModel.svelte";
    import DataExplorer from "./components/DataExplorer.svelte";
    import Analytics from "./components/Analytics.svelte";
    import { DropdownMenu } from "bits-ui";
    import Icon from "./components/Icon.svelte";
    import { onMount } from "svelte";
    import { get } from "./lib/api.js";

    const pages = [
        { id: "overview", label: "Overview", icon: "overview" },
        { id: "explorer", label: "Data explorer", icon: "database" },
        { id: "objects", label: "Objects", icon: "objects" },
        { id: "graph", label: "Graph", icon: "graph" },
        { id: "model", label: "Data model", icon: "model" },
        { id: "import", label: "Data import", icon: "import" },
        { id: "analytics", label: "Analytics", icon: "analytics" }
    ];
    let page = $state("overview");
    let opened = $state(["overview"]);
    let theme = $state("dark");
    let connection = $state("Connecting");
    let revision = $state(0);
    let analyticsSource = $state("");
    let explorerSource = $state("");

    function navigate(target, source) {
        if (target === "analytics" && typeof source === "string") analyticsSource = source;
        if (target === "explorer" && typeof source === "string") explorerSource = source;
        if (!opened.includes(target)) opened = [...opened, target];
        page = target;
        if (target === "overview") revision++;
    }

    function changeTheme(value) {
        theme = value;
        document.documentElement.dataset.theme = value;
        localStorage.setItem("prodexa-theme", value);
    }

    onMount(() => {
        const stored = localStorage.getItem("prodexa-theme");
        changeTheme(["dark", "light", "system"].includes(stored) ? stored : "dark");
        const controller = new AbortController();
        async function check() {
            try {
                await get("/object-types", { limit: 1 }, controller.signal);
                if (!controller.signal.aborted) connection = "Connected";
            } catch {
                if (!controller.signal.aborted) connection = "API unavailable";
            }
        }
        check();
        const timer = setInterval(check, 15000);
        return () => { clearInterval(timer); controller.abort(); };
    });
</script>

<div class="app-shell">
    <header class="topbar">
        <button class="brand" aria-label="Prodexa overview" onclick={() => navigate("overview")}><span class="mark"><Icon name="database"/></span><strong>Prodexa</strong></button>
        <nav aria-label="Workspace">
            {#each pages as item (item.id)}
                <button class:active={page === item.id} aria-current={page === item.id ? "page" : undefined} onclick={() => navigate(item.id)}><Icon name={item.icon}/><span>{item.label}</span></button>
            {/each}
        </nav>
        <div class="top-actions">
            <a href="/swagger" title="API documentation">API <Icon name="external"/></a>
            <DropdownMenu.Root>
                <DropdownMenu.Trigger class="icon-button" aria-label="Appearance"><Icon name="settings"/></DropdownMenu.Trigger>
                <DropdownMenu.Portal>
                    <DropdownMenu.Content class="menu" sideOffset={6} align="end">
                        <div class="sidebar-label px-2">Appearance</div>
                        {#each ["dark", "light", "system"] as value}
                            <DropdownMenu.Item class="menu-item" onSelect={() => changeTheme(value)}><span class="capitalize">{value}</span>{#if theme === value}<Icon name="check"/>{/if}</DropdownMenu.Item>
                        {/each}
                    </DropdownMenu.Content>
                </DropdownMenu.Portal>
            </DropdownMenu.Root>
        </div>
    </header>
    <main>
        {#if opened.includes("overview")}<div hidden={page !== "overview"} class="workspace-section"><Overview {revision} onnavigate={navigate}/></div>{/if}
        {#if opened.includes("import")}<div hidden={page !== "import"} class="workspace-section"><Import onnavigate={navigate}/></div>{/if}
        {#if opened.includes("explorer")}<div hidden={page !== "explorer"} class="workspace-section"><DataExplorer active={page === "explorer"} initialSource={explorerSource}/></div>{/if}
        {#if opened.includes("objects")}<div hidden={page !== "objects"} class="workspace-section"><Objects/></div>{/if}
        {#if opened.includes("graph")}<div hidden={page !== "graph"} class="workspace-section"><Objects graphOnly={true}/></div>{/if}
        {#if opened.includes("model")}<div hidden={page !== "model"} class="workspace-section"><DataModel/></div>{/if}
        {#if opened.includes("analytics")}<div hidden={page !== "analytics"} class="workspace-section"><Analytics active={page === "analytics"} initialSource={analyticsSource}/></div>{/if}
    </main>
    <footer class="statusbar"><span class="connection"><span class="status-dot" class:online={connection === "Connected"} class:offline={connection === "API unavailable"}></span>{connection}</span><span>Manufacturing data platform</span><span class="ml-auto">{pages.find(item => item.id === page)?.label}</span></footer>
</div>
