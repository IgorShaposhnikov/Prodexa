<script>
    import { onMount, onDestroy } from "svelte";
    import { Tabs } from "bits-ui";
    import { catalog, get, objectPath, observationValue } from "../lib/api.js";
    import Graph from "./Graph.svelte";

    const size = 20;
    let types = $state([]);
    let relationTypes = $state({});
    let definitions = $state({});
    let search = $state("");
    let typeId = $state("");
    let offset = $state(0);
    let rows = $state([]);
    let hasMore = $state(false);
    let catalogError = $state("");
    let catalogBusy = $state(false);
    let sourceSystem = $state("");
    let externalId = $state("");
    let aliasError = $state("");
    let selected = $state(null);
    let selectedId = $state("");
    let tab = $state("graph");
    let depth = $state(2);
    let direction = $state("both");
    let limit = $state(50);
    let parameterId = $state("");
    let graph = $state(null);
    let detailRows = $state([]);
    let detailOffset = $state(0);
    let detailMore = $state(false);
    let detailError = $state("");
    let contentError = $state("");
    let detailBusy = $state(false);
    let listRequest;
    let selectionRequest;
    let contentRequest;
    let aliasRequest;
    let metadataRequest;

    async function refresh() {
        metadataRequest?.abort();
        const controller = new AbortController();
        metadataRequest = controller;
        catalogError = "";
        try {
            const [objectTypes, relationKinds, parameters] = await Promise.all([
                catalog("/object-types", controller.signal),
                catalog("/relation-types", controller.signal),
                catalog("/parameter-definitions", controller.signal)
            ]);
            if (controller.signal.aborted) return;
            types = objectTypes;
            relationTypes = Object.fromEntries(relationKinds.map(item => [item.id, item.name]));
            definitions = Object.fromEntries(parameters.map(item => [item.id, item]));
            await list(0);
        } catch (error) {
            if (!controller.signal.aborted) catalogError = error.message;
        }
    }

    async function list(start) {
        listRequest?.abort();
        const controller = new AbortController();
        listRequest = controller;
        catalogBusy = true;
        catalogError = "";
        try {
            const page = await get("/objects", { search, typeId, offset: start, limit: size + 1 }, controller.signal);
            if (controller.signal.aborted) return;
            rows = page.slice(0, size);
            hasMore = page.length > size;
            offset = start;
        } catch (error) {
            if (!controller.signal.aborted) catalogError = error.message;
        } finally {
            if (!controller.signal.aborted) catalogBusy = false;
        }
    }

    async function select(id) {
        aliasRequest?.abort();
        selectionRequest?.abort();
        contentRequest?.abort();
        const controller = new AbortController();
        selectionRequest = controller;
        selectedId = id;
        selected = null;
        graph = null;
        detailRows = [];
        detailError = "";
        contentError = "";
        parameterId = "";
        try {
            const item = await get(objectPath(id), {}, controller.signal);
            if (controller.signal.aborted) return;
            selected = item;
            await loadContent(0);
        } catch (error) {
            if (!controller.signal.aborted) detailError = error.message;
        }
    }

    async function resolveAlias(event) {
        event.preventDefault();
        aliasRequest?.abort();
        const controller = new AbortController();
        aliasRequest = controller;
        aliasError = "";
        try {
            const item = await get("/object-aliases/resolve", { sourceSystem, externalId }, controller.signal);
            if (!controller.signal.aborted) await select(item.id);
        } catch (error) {
            if (!controller.signal.aborted) aliasError = error.message;
        }
    }

    async function loadContent(start = 0, activeTab = tab) {
        if (!selected) return;
        contentRequest?.abort();
        const controller = new AbortController();
        contentRequest = controller;
        detailBusy = true;
        contentError = "";
        graph = null;
        detailRows = [];
        detailMore = false;
        detailOffset = start;
        const id = selected.id;
        try {
            if (activeTab === "graph") {
                const result = await get(objectPath(id, "/graph"), { depth, direction, limit }, controller.signal);
                if (!controller.signal.aborted) graph = result;
            } else {
                const page = await get(objectPath(id, "/" + activeTab), {
                    offset: start, limit: size + 1,
                    parameterId: activeTab === "parameters" ? parameterId : undefined
                }, controller.signal);
                if (controller.signal.aborted) return;
                detailRows = page.slice(0, size);
                detailMore = page.length > size;
            }
        } catch (error) {
            if (!controller.signal.aborted) contentError = error.message;
        } finally {
            if (!controller.signal.aborted) detailBusy = false;
        }
    }

    function changeTab(value) {
        tab = value;
        loadContent(0, value);
    }

    onMount(() => { refresh(); });
    onDestroy(() => {
        for (const controller of [listRequest, selectionRequest, contentRequest, aliasRequest, metadataRequest]) controller?.abort();
    });
</script>

<div class="page-heading">
    <div><p class="eyebrow">TRACEABILITY</p><h1>Objects &amp; graph</h1><p>Explore canonical objects, their relationships and recorded measurements.</p></div>
    <button class="secondary" onclick={refresh}>Refresh catalog</button>
</div>
<div class="grid items-start gap-5 lg:grid-cols-[280px_minmax(0,1fr)]">
    <aside class="panel">
        <h2 class="font-semibold">Object catalog</h2>
        <form class="mt-4 grid gap-3" onsubmit={event => { event.preventDefault(); list(0); }}>
            <label class="label">Identifier or name<input class="field" type="search" bind:value={search} placeholder="Search objects"></label>
            <label class="label">Object type<select class="field" bind:value={typeId}><option value="">All types</option>{#each types as item (item.id)}<option value={item.id}>{item.name}</option>{/each}</select></label>
            <button class="primary" disabled={catalogBusy}>Search</button>
        </form>
        {#if catalogError}<p class="error mt-3" role="alert">{catalogError}</p>{/if}
        <div class="mt-4 grid max-h-[520px] gap-1 overflow-auto" aria-busy={catalogBusy}>
            {#each rows as item (item.id)}
                <button class="rounded-md border border-line p-3 text-left text-sm hover:bg-slate-50 aria-current:bg-teal-50 aria-current:border-brand" aria-current={selectedId === item.id ? "true" : undefined} onclick={() => select(item.id)}>
                    <strong class="block break-all">{item.name}</strong><span class="block break-all text-xs text-muted">{item.id}</span>
                </button>
            {:else}<p class="text-sm text-muted">{catalogBusy ? "Loading…" : "No objects match. Import production objects first."}</p>{/each}
        </div>
        <div class="mt-3 flex items-center justify-between gap-2"><button class="secondary" disabled={catalogBusy || offset === 0} onclick={() => list(Math.max(0, offset - size))}>Previous</button><span class="text-xs text-muted">{Math.floor(offset / size) + 1}</span><button class="secondary" disabled={catalogBusy || !hasMore} onclick={() => list(offset + size)}>Next</button></div>
        <form class="mt-5 grid gap-3 border-t border-line pt-5" onsubmit={resolveAlias}>
            <h3 class="font-semibold">Find by external identity</h3>
            <label class="label">Source namespace<input class="field" bind:value={sourceSystem} required maxlength="100" placeholder="CROSS-ERP"></label>
            <label class="label">External identifier<input class="field" bind:value={externalId} required maxlength="100" placeholder="LOT-9001"></label>
            <button class="secondary">Resolve object</button>
            {#if aliasError}<p class="error" role="alert">{aliasError}</p>{/if}
        </form>
    </aside>
    <div class="min-w-0">
        {#if detailError}<p class="error" role="alert">{detailError}</p>
        {:else if !selected}
            <section class="panel"><h2 class="font-semibold">{selectedId ? "Loading object…" : "Select a production object"}</h2><p class="mt-2 text-sm text-muted">Choose a record from the catalog or find it by external identity.</p></section>
        {:else}
            <section class="panel">
                <p class="text-xs font-semibold uppercase tracking-wide text-brand">{types.find(item => item.id === selected.typeId)?.name || selected.typeId}</p>
                <h2 class="mt-1 break-all text-2xl font-bold">{selected.name}</h2><p class="mt-1 break-all font-mono text-xs text-muted">{selected.id}</p>
                {#if selected.equipmentId}<p class="mt-2 text-sm">Equipment: {selected.equipmentId}</p>{/if}
                {#if selected.materialLotId}<p class="mt-2 text-sm">Material lot: {selected.materialLotId}</p>{/if}
                <Tabs.Root value={tab} onValueChange={changeTab} class="mt-5">
                    <Tabs.List class="mb-4 flex flex-wrap gap-1 border-b border-line pb-3" aria-label="Object details">
                        <Tabs.Trigger value="graph" class="tab">Graph</Tabs.Trigger>
                        <Tabs.Trigger value="parameters" class="tab">Parameters</Tabs.Trigger>
                        <Tabs.Trigger value="relations" class="tab">Direct links</Tabs.Trigger>
                        <Tabs.Trigger value="aliases" class="tab">External IDs</Tabs.Trigger>
                    </Tabs.List>
                    {#if contentError}<p class="error mb-3" role="alert">{contentError}</p>{/if}
                    {#if detailBusy}<p class="mb-3 text-sm text-muted" role="status">Loading…</p>{/if}
                    <Tabs.Content value="graph">
                        <form class="mb-4 grid items-end gap-3 sm:grid-cols-2 xl:grid-cols-4" onsubmit={event => { event.preventDefault(); loadContent(); }}>
                            <label class="label">Depth<select class="field" bind:value={depth}>{#each [0,1,2,3,4,5] as n}<option value={n}>{n}</option>{/each}</select></label>
                            <label class="label">Direction<select class="field" bind:value={direction}><option value="both">Both</option><option value="outgoing">Outgoing</option><option value="incoming">Incoming</option></select></label>
                            <label class="label">Edge limit<select class="field" bind:value={limit}>{#each [50,100,250,500] as n}<option value={n}>{n}</option>{/each}</select></label>
                            <button class="primary" disabled={detailBusy}>Update graph</button>
                        </form>
                        {#if graph}
                            <p class="mb-3 text-sm font-medium">{graph.objects.length} objects · {graph.relations.length} relationships <span class="text-muted">· Apache AGE</span></p>
                            {#if graph.truncated}<p class="mb-3 rounded-md bg-amber-50 p-3 text-sm text-amber-900">Edge limit reached. The neighborhood is incomplete.</p>{/if}
                            <Graph {graph} {relationTypes} onselect={select}/>
                        {/if}
                    </Tabs.Content>
                    <Tabs.Content value="parameters">
                        <label class="label mb-4 max-w-xs">Parameter<select class="field" bind:value={parameterId} onchange={() => loadContent(0)}><option value="">All parameters</option>{#each Object.values(definitions) as definition (definition.id)}<option value={definition.id}>{definition.name}</option>{/each}</select></label>
                        <div class="overflow-auto"><table class="w-full text-sm"><thead><tr><th>Parameter</th><th>Value</th><th>Unit</th><th>Observed at (UTC)</th><th>Relationship</th></tr></thead><tbody>
                            {#each detailRows as item (item.id)}<tr><td>{definitions[item.parameterId]?.name || item.parameterId}</td><td>{String(observationValue(item))}</td><td>{definitions[item.parameterId]?.unitId || "—"}</td><td>{item.observedAt}</td><td>{item.relationId || "—"}</td></tr>
                            {:else}{#if !detailBusy}<tr><td colspan="5" class="text-muted">No observations.</td></tr>{/if}{/each}
                        </tbody></table></div>
                    </Tabs.Content>
                    <Tabs.Content value="relations">
                        <div class="overflow-auto"><table class="w-full text-sm"><thead><tr><th>From</th><th>Relationship</th><th>To</th></tr></thead><tbody>
                            {#each detailRows as item (item.id)}<tr><td><button class="link" onclick={() => select(item.fromObjectId)}>{item.fromObjectId}</button></td><td>{relationTypes[item.relationTypeId] || item.relationTypeId}</td><td><button class="link" onclick={() => select(item.toObjectId)}>{item.toObjectId}</button></td></tr>
                            {:else}{#if !detailBusy}<tr><td colspan="3" class="text-muted">No direct links.</td></tr>{/if}{/each}
                        </tbody></table></div>
                    </Tabs.Content>
                    <Tabs.Content value="aliases">
                        <div class="overflow-auto"><table class="w-full text-sm"><thead><tr><th>Source namespace</th><th>External identifier</th></tr></thead><tbody>
                            {#each detailRows as item (item.id)}<tr><td>{item.sourceSystem}</td><td>{item.externalId}</td></tr>
                            {:else}{#if !detailBusy}<tr><td colspan="2" class="text-muted">No registered aliases.</td></tr>{/if}{/each}
                        </tbody></table></div>
                    </Tabs.Content>
                    {#if tab !== "graph"}
                        <div class="mt-4 flex justify-between gap-2"><button class="secondary" disabled={detailBusy || detailOffset === 0} onclick={() => loadContent(Math.max(0, detailOffset - size))}>Previous</button><span class="self-center text-xs text-muted">Page {Math.floor(detailOffset / size) + 1}</span><button class="secondary" disabled={detailBusy || !detailMore} onclick={() => loadContent(detailOffset + size)}>Next</button></div>
                    {/if}
                </Tabs.Root>
            </section>
        {/if}
    </div>
</div>
