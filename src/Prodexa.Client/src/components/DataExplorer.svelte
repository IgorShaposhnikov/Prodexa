<script>
    import { untrack } from "svelte";
    import { get } from "../lib/api.js";
    import Select from "./Select.svelte";
    import DataTable from "./DataTable.svelte";
    import { csvPage } from "../lib/explorer-export.mjs";
    import { Dialog } from "bits-ui";
    let { active = true, initialSource = "" } = $props();
    let sources = $state([]);
    let kind = $state("events");
    const entityTypes = ["PlanTask","PlanTaskRevision","Execution","MaterialDefinition","MaterialLot","MaterialMovement","MaterialDefinitionVersion","ConsumptionNorm","PlanTaskNorm","ObjectType","RelationType","ParameterDefinition","ProductionObject","ObjectRelation","ObjectParameter","ObjectAlias"];
    let recordType = $state("");
    let targetId = $state("");
    let searchText = $state("");
    let search = $state("");
    let descending = $state(false);
    let sortLabel = $derived(kind === "events" ? "Event start" : kind === "provenance" ? "Received at" : "Identifier");
    let searchPlaceholder = $derived(kind === "events" ? "ID, equipment or reason code" : kind === "provenance" ? "Source or target record ID" : "Canonical ID");
    let recordTypes = $derived([...new Set(sources.filter(item => !source || item.sourceSystem === source).flatMap(item => item.recordTypes.map(row => row.recordType)))].sort());
    let filtersExpanded = $state(true);
    let source = $state("");
    let datasetId = $state("");
    let datasets = $state([]);
    let equipment = $state("");
    let coverage = $state([]);
    let rows = $state([]);
    let offset = $state(0);
    let more = $state(false);
    let busy = $state(false);
    let error = $state("");
    let selected = $state(null);
    let detailOpen = $state(false);
    let sourceFilter = $state("");
    let typeFilter = $state("");
    let visibleSources = $derived(sources.filter(item => item.sourceSystem.toLowerCase().includes(sourceFilter.toLowerCase())));
    let visibleTypes = $derived(entityTypes.filter(type => type.toLowerCase().includes(typeFilter.toLowerCase())));
    let columns = $derived(kind === "events" ? ["id","equipmentId","startAt","endAt","reasonCode","isPlanned","comment"] : kind === "equipment" ? ["id"] : kind !== "provenance" ? [...new Set(rows.flatMap(row => Object.keys(row)))] : ["sourceSystem","recordType","sourceRecordId","sourceRevision","targetId","sourceEventAt","receivedAt","payloadHash"]);

    function applySearch(event) {
        event.preventDefault();
        search = searchText.trim();
        load(0);
    }

    function clearSearch() {
        searchText = "";
        search = "";
        load(0);
    }

    function selectKind(value) {
        kind = value;
        searchText = "";
        search = "";
        descending = false;
        targetId = "";
        recordType = "";
        load(0);
    }

    function inspect(row) {
        selected = row;
        detailOpen = true;
    }

    function provenance() {
        const id = selected?.id ?? (kind === "PlanTaskNorm" && selected ? selected.taskRevisionId+"/"+selected.materialId : "");
        if (!id || kind === "provenance") return;
        recordType = kind === "events" ? "Downtime" : kind === "equipment" ? "Equipment" : kind;
        targetId = id;
        search = "";
        searchText = "";
        descending = false;
        detailOpen = false;
        kind = "provenance";
        load(0);
    }

    function exportPage() {
        const blob = new Blob([csvPage(columns, rows)],{type:"text/csv;charset=utf-8"});
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = url;
        link.download = (kind + "-" + (source || "all") + (datasetId ? "-"+datasetId : "") + "-page-" + (Math.floor(offset/50)+1)).replace(/[^a-zA-Z0-9_.-]/g,"_") + ".csv";
        link.click();
        setTimeout(() => URL.revokeObjectURL(url),1000);
    }

    async function load(start = 0, refresh = false) {
        busy = true;
        error = "";
        try {
            if (refresh) {
                sources = (await get("/storage-overview")).sources;
                datasets = source ? await get("/explorer/datasets",{sourceSystem:source}) : [];
                if (!datasets.some(item => item.datasetId === datasetId)) datasetId = "";
                coverage = await get("/equipment/coverage",{sourceSystem:source,datasetId});
                if (!coverage.some(item => item.equipmentId === equipment)) equipment = "";
                if (!recordTypes.includes(recordType)) recordType = "";
            }
            const path = kind === "events" ? "/equipment/events" : kind === "equipment" ? "/equipment" : kind === "provenance" ? "/explorer/provenance" : "/explorer/records/" + encodeURIComponent(kind);
            const data = await get(path,{sourceSystem:source,datasetId,equipmentId:kind === "events" ? equipment : undefined,recordType:kind === "provenance" ? recordType : undefined,targetId:kind === "provenance" ? targetId.trim() : undefined,search,descending,offset:start,limit:51});
            rows = data.slice(0,50);
            more = data.length > 50;
            offset = start;
        } catch (reason) { error = reason.message; rows = []; more = false; }
        finally { busy = false; }
    }
    let lastInitialSource;
    $effect(() => {
        const requestedSource = initialSource;
        if (active) {
            untrack(() => {
                if (lastInitialSource !== requestedSource) {
                    source = requestedSource;
                    datasetId = "";
                    lastInitialSource = requestedSource;
                }
                load(0,true);
            });
        }
    });
</script>
<div class="page-heading"><div><p class="eyebrow">STORAGE</p><h1>Data explorer</h1><p>Inspect canonical records persisted in PostgreSQL.</p></div><button class="secondary" disabled={busy} onclick={() => load(0,true)}>Refresh</button></div>
<div class="workspace-split">
    <aside class="workspace-sidebar"><p class="sidebar-label">SOURCES</p><label class="mb-2">Filter sources<input type="search" bind:value={sourceFilter} placeholder="Search sources…"/></label><nav aria-label="Explorer sources">
        <button class:active={!source} disabled={busy} onclick={() => {source="";datasetId="";load(0,true);}}>All sources</button>
        {#each visibleSources as item (item.sourceSystem)}<button class:active={source===item.sourceSystem} disabled={busy} onclick={() => {source=item.sourceSystem;datasetId="";load(0,true);}}><span class="min-w-0 break-all">{item.sourceSystem}</span></button>{/each}
    </nav><div class="sidebar-divider"></div><p class="sidebar-label">RECORD TYPES</p><label class="mb-2">Filter types<input type="search" bind:value={typeFilter} placeholder="Search types…"/></label><nav aria-label="Explorer record types"><button class:active={kind==="events"} disabled={busy} onclick={() => selectKind("events")}>Downtime</button><button class:active={kind==="equipment"} disabled={busy} onclick={() => selectKind("equipment")}>Equipment</button><button class:active={kind==="provenance"} disabled={busy} onclick={() => selectKind("provenance")}>Source revisions</button>{#each visibleTypes as type}<button class:active={kind===type} disabled={busy} onclick={() => selectKind(type)}>{type}</button>{/each}</nav></aside>
    <div class="workspace-content min-[681px]:flex min-[681px]:flex-col"><section class="panel min-[681px]:mb-0 min-[681px]:flex min-[681px]:min-h-0 min-[681px]:flex-1 min-[681px]:flex-col"><div class="flex shrink-0 flex-wrap items-center justify-between gap-2"><div class="min-w-0"><h2>{kind === "events" ? "Downtime events" : kind === "equipment" ? "Equipment" : kind === "provenance" ? "Source revisions" : kind}</h2>{#if !filtersExpanded}<p class="break-words text-xs">{[source || "All sources", datasetId || "All datasets", kind === "events" ? equipment || "All equipment" : "", search, descending ? "Descending" : "Ascending"].filter(Boolean).join(" · ")}</p>{/if}</div><button type="button" class="secondary inline-flex items-center gap-2" aria-expanded={filtersExpanded} aria-controls="explorer-filters" onclick={() => filtersExpanded = !filtersExpanded}>{filtersExpanded ? "Hide filters" : "Show filters"}<svg viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true" class={"motion-safe:transition-transform " + (filtersExpanded ? "rotate-180" : "")}><path d="m4 6 4 4 4-4"/></svg></button></div><div id="explorer-filters" class="shrink-0" hidden={!filtersExpanded}><p>Stored records, not original CSV rows. Source and dataset filters use recorded provenance.</p><form class="grid grid-cols-1 gap-2 my-2 min-[681px]:grid-cols-2 xl:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_auto]" onsubmit={applySearch}>
        <label>Dataset<Select label="Explorer dataset" bind:value={datasetId} options={[{value:"",label:"All records (including unassigned)"},...datasets.map(item=>({value:item.datasetId,label:item.datasetId+" · "+item.recordCount+" revisions"}))]} disabled={busy || !source} onchange={() => load(0,true)}/></label>
        {#if kind === "events"}<label>Equipment<Select label="Explorer equipment" bind:value={equipment} options={[{value:"",label:"All equipment"},...coverage.map(item=>({value:item.equipmentId,label:item.equipmentId}))]} disabled={busy} onchange={() => load(0)}/></label>{/if}
        {#if kind === "provenance"}<label>Record type<Select label="Provenance record type" bind:value={recordType} options={[{value:"",label:"All record types"},...recordTypes.map(value=>({value,label:value}))]} disabled={busy} onchange={() => load(0)}/></label><label>Canonical target ID<input class="h-8" bind:value={targetId} placeholder="Exact identifier"/></label>{/if}
        <label>Search records<input class="h-8" type="search" bind:value={searchText} placeholder={searchPlaceholder} disabled={busy}/></label><label>Sort by {sortLabel}<Select label="Record sort direction" bind:value={descending} options={[{value:false,label:"Ascending"},{value:true,label:"Descending"}]} disabled={busy} onchange={() => load(0)}/></label><div class="flex flex-wrap gap-2 self-end"><button class="primary h-8" disabled={busy}>Search</button><button type="button" class="secondary h-8" disabled={busy || (!searchText && !search)} onclick={clearSearch}>Clear</button></div></form></div>
        {#if search}<p class="muted mb-2">Matching records: {search}</p>{/if}
        {#if error}<p class="error" role="alert">{error}</p>{/if}
        <div class="relative flex min-h-40 flex-1 flex-col" aria-busy={busy}>
            {#if rows.length}<DataTable {columns} {rows} oninspect={inspect} fill={true}/>{:else}<p class="m-auto p-4">{busy?"Loading…":"No matching records."}</p>{/if}
            {#if busy && rows.length}<div class="absolute inset-0 z-10 grid place-items-center rounded bg-[var(--surface)]/80" role="status"><span class="flex items-center gap-2"><span aria-hidden="true" class="size-4 rounded-full border-2 border-brand border-r-transparent motion-safe:animate-spin"></span>Loading…</span></div>{/if}
        </div>
        <div class="actions shrink-0"><button class="secondary" disabled={busy || !rows.length} onclick={exportPage}>Export current page (CSV)</button><button class="secondary" disabled={busy || !offset} onclick={() => load(Math.max(0,offset-50))}>Previous</button><span class="self-center text-muted">{rows.length ? offset+1 : 0}–{offset+rows.length}</span><button class="secondary" disabled={busy || !more} onclick={() => load(offset+50)}>Next</button></div>
    </section></div>
</div>

<Dialog.Root bind:open={detailOpen}>
    <Dialog.Portal>
        <Dialog.Overlay class="fixed inset-0 z-[70] bg-black/60"/>
        <Dialog.Content class="fixed left-1/2 top-1/2 z-[71] max-h-[85dvh] w-[min(680px,calc(100vw-24px))] -translate-x-1/2 -translate-y-1/2 overflow-auto rounded-md border border-line bg-[var(--surface)] p-4 shadow-xl">
            <div class="section-heading"><div><Dialog.Title class="text-lg font-semibold">Record details</Dialog.Title><Dialog.Description class="muted">Stored record fields and source provenance.</Dialog.Description></div><Dialog.Close class="icon-button" aria-label="Close record details">×</Dialog.Close></div>
            {#if selected}
                <dl class="source-properties">
                    {#each Object.entries(selected) as [key,value]}<dt>{key}</dt><dd class="break-all whitespace-pre-wrap">{value == null ? "—" : typeof value === "object" ? JSON.stringify(value,null,2) : String(value)}</dd>{/each}
                </dl>
                {#if kind !== "provenance" && (selected.id || kind === "PlanTaskNorm")}<div class="actions"><button class="primary" onclick={provenance}>View source revisions</button></div>{/if}
            {/if}
        </Dialog.Content>
    </Dialog.Portal>
</Dialog.Root>
