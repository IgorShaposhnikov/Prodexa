<script>
    import { onMount } from "svelte";
    import { get } from "../lib/api.js";
    import Select from "./Select.svelte";
    import DataTable from "./DataTable.svelte";
    let sources = $state([]);
    let source = $state("");
    let equipment = $state("");
    let coverage = $state([]);
    let rows = $state([]);
    let offset = $state(0);
    let more = $state(false);
    let busy = $state(false);
    let error = $state("");
    const columns = ["id","equipmentId","startAt","endAt","reasonCode","isPlanned","comment"];

    async function load(start = 0, refresh = false) {
        busy = true;
        error = "";
        try {
            if (refresh) {
                sources = (await get("/storage-overview")).sources;
                coverage = await get("/equipment/coverage",{sourceSystem:source});
                if (!coverage.some(item => item.equipmentId === equipment)) equipment = "";
            }
            const data = await get("/equipment/events",{sourceSystem:source,equipmentId:equipment,offset:start,limit:51});
            rows = data.slice(0,50);
            more = data.length > 50;
            offset = start;
        } catch (reason) { error = reason.message; rows = []; more = false; }
        finally { busy = false; }
    }
    onMount(() => { load(0,true); });
</script>
<div class="page-heading"><div><p class="eyebrow">STORAGE</p><h1>Data explorer</h1><p>Inspect canonical records persisted in PostgreSQL.</p></div><button class="secondary" disabled={busy} onclick={() => load(0,true)}>Refresh</button></div>
<div class="workspace-split">
    <aside class="workspace-sidebar"><p class="sidebar-label">SOURCES</p><nav aria-label="Explorer sources">
        <button class:active={!source} disabled={busy} onclick={() => {source="";load(0,true);}}>All sources</button>
        {#each sources as item (item.sourceSystem)}<button class:active={source===item.sourceSystem} disabled={busy} onclick={() => {source=item.sourceSystem;load(0,true);}}><span class="min-w-0 break-all">{item.sourceSystem}</span></button>{/each}
    </nav></aside>
    <div class="workspace-content"><section class="panel"><h2>Downtime events</h2><p>Stored records, not original CSV rows. Source filter uses recorded provenance.</p>
        <div class="fields-grid"><label>Equipment<Select label="Explorer equipment" bind:value={equipment} options={[{value:"",label:"All equipment"},...coverage.map(item=>({value:item.equipmentId,label:item.equipmentId}))]} disabled={busy} onchange={() => load(0)}/></label></div>
        {#if error}<p class="error" role="alert">{error}</p>{/if}
        {#if rows.length}<DataTable {columns} {rows}/>{:else}<p>{busy?"Loading…":"No matching records."}</p>{/if}
        <div class="actions"><button class="secondary" disabled={busy || !offset} onclick={() => load(Math.max(0,offset-50))}>Previous</button><span class="self-center text-muted">{rows.length ? offset+1 : 0}–{offset+rows.length}</span><button class="secondary" disabled={busy || !more} onclick={() => load(offset+50)}>Next</button></div>
    </section></div>
</div>
