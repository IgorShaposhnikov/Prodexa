<script>
    import { get } from "../lib/api.js";
    import Select from "./Select.svelte";
    import UtcDateField from "./UtcDateField.svelte";
    import { untrack } from "svelte";
    import DataTable from "./DataTable.svelte";
    const reports = ["Production tasks", "Equipment downtime", "Material consumption"];
    let report = $state(1);
    let equipment = $state("");
    let { active = true, initialSource = "" } = $props();
    let source = $state("");
    let sources = $state([]);
    let coverage = $state([]);
    let loading = $state(false);
    const minute = value => new Date(value).toISOString().slice(0,16);

    function selectEquipment(value) {
        equipment = value;
        result = null;
        const item = coverage.find(row => row.equipmentId === value);
        start = item ? minute(item.firstAt) : "";
        end = item?.lastAt ? minute(Math.ceil(Date.parse(item.lastAt)/60000)*60000) : "";
    }

    async function refresh() {
        loading = true;
        error = "";
        result = null;
        try {
            sources = (await get("/storage-overview")).sources;
            coverage = await get("/equipment/coverage",{sourceSystem:source});
            selectEquipment(coverage.some(item => item.equipmentId === equipment) ? equipment : coverage[0]?.equipmentId || "");
        } catch (reason) { error = reason.message; }
        finally { loading = false; }
    }

    $effect(() => {
        if (active) {
            source = initialSource;
            untrack(() => refresh());
        }
    });

    function preset(days) {
        const item = coverage.find(row => row.equipmentId === equipment);
        if (!item?.lastAt) return;
        start = minute(item.firstAt);
        const last = Math.ceil(Date.parse(item.lastAt)/60000)*60000;
        end = minute(days ? Math.min(last,Date.parse(start+"Z")+days*86400000) : last);
        result = null;
    }
    let start = $state("");
    let end = $state("");
    let asOf = $state(minute(Date.now()));
    let result = $state(null);
    let error = $state("");
    let busy = $state(false);
    let rows = $derived(result == null ? [] : Array.isArray(result) ? result : [result]);
    let columns = $derived([...new Set(rows.flatMap(row => Object.keys(row)))]);
    const number = value => Number(value).toLocaleString(undefined,{maximumFractionDigits:2});
    let windowMinutes = $derived(result && report === 1 ? (Date.parse(result.periodEnd)-Date.parse(result.periodStart))/60000 : 0);
    let downtimeBars = $derived(result && report === 1 ? [["Total downtime",result.downtimeMinutes],["Planned",result.plannedDowntimeMinutes],["Unplanned",result.unplannedDowntimeMinutes]] : []);

    function utc(value) {
        if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) throw new Error("Enter a UTC date and time in YYYY-MM-DDTHH:mm format.");
        const date = new Date(value + "Z");
        if (!Number.isFinite(date.getTime()) || date.toISOString().slice(0,16) !== value) throw new Error("Enter a valid UTC date and time.");
        return date.toISOString();
    }

    async function run(event) {
        event.preventDefault();
        busy = true; error = ""; result = null;
        try {
            if (report === 1) {
                if (!equipment || !start || !end || start >= end) throw new Error("The end must be later than the start.");
                result = await get("/equipment/" + encodeURIComponent(equipment.trim()) + "/downtime", { periodStart: utc(start), periodEnd: utc(end), sourceSystem:source });
            } else {
                result = await get(report === 0 ? "/production/overdue-tasks" : "/materials/consumption-variance", { asOf: utc(asOf) });
            }
        } catch (reason) { error = reason.message; }
        finally { busy = false; }
    }
</script>
<div class="page-heading"><div><p class="eyebrow">REPORTS</p><h1>Analytics</h1><p>Run the existing production, equipment and material calculations.</p></div></div>
<div class="workspace-split"><aside class="workspace-sidebar"><p class="sidebar-label">REPORTS</p><nav aria-label="Reports">{#each reports as item, i}<button class:active={report === i} disabled={busy} onclick={() => { report = i; result = null; error = ""; }}>{item}</button>{/each}</nav></aside>
<div class="workspace-content"><section class="panel"><h2>{reports[report]}</h2><form class="fields-grid" novalidate onsubmit={run}>{#if report === 1}<label>Source<Select label="Analytics source" bind:value={source} options={[{value:"",label:"All sources"},...sources.map(item=>({value:item.sourceSystem,label:item.sourceSystem}))]} onchange={refresh} disabled={busy || loading}/></label><label>Equipment ID<Select label="Equipment ID" bind:value={() => equipment,selectEquipment} options={coverage.map(item=>({value:item.equipmentId,label:item.equipmentId}))} disabled={busy || loading}/></label><div class="self-end"><button type="button" class="secondary" onclick={refresh} disabled={busy || loading}>Refresh available data</button></div><UtcDateField label="Period start (UTC)" bind:value={() => start,value => {start=value;result=null;}}/><UtcDateField label="Period end (UTC)" bind:value={() => end,value => {end=value;result=null;}}/>{:else}<UtcDateField label="As of (UTC)" bind:value={() => asOf,value => {asOf=value;result=null;}}/>{/if}<div class="self-end"><button type="submit" class="primary" disabled={busy || loading || (report === 1 ? !equipment || !start || !end : !asOf)}>Run report</button></div></form>{#if report === 1}<div class="actions">{#each [[1,"First day"],[7,"First week"],[30,"First 30 days"],[0,"All observed dates"]] as [days,label]}<button class="secondary" onclick={() => preset(days)} disabled={busy || loading || !equipment}>{label}</button>{/each}</div>{#if !coverage.length && !loading}<p class="notice">No downtime events for this source. Import data or choose another source.</p>{/if}<p class="footnote">Observed event bounds are not a production calendar. Availability is calculated over the full reporting window. It is not OEE.</p>{/if}{#if error}<p class="error" role="alert">{error}</p>{/if}</section>
{#if result !== null}<section class="panel"><h2>Report result</h2>
    {#if report === 1}
        <p>{result.equipmentId} · {result.periodStart} — {result.periodEnd}</p>
        <div class="summary-grid"><div class="metric"><span>Availability</span><strong>{number(result.availabilityPercent)}%</strong></div><div class="metric"><span>Downtime (min)</span><strong>{number(result.downtimeMinutes)}</strong></div><div class="metric"><span>Downtime events</span><strong>{result.eventCount}</strong></div><div class="metric"><span>Window (min)</span><strong>{number(windowMinutes)}</strong></div></div>
        <div class="mt-5 grid gap-4" aria-label="Downtime breakdown"><h3>Downtime breakdown</h3>
            {#each downtimeBars as [label,minutes],index}
                <div><div class="mb-1 flex flex-wrap justify-between gap-2"><span>{label}</span><strong>{number(minutes)} min</strong></div><div class="h-3 overflow-hidden rounded bg-[var(--control)]" role="meter" aria-label={label} aria-valuemin="0" aria-valuemax={windowMinutes} aria-valuenow={Number(minutes)}><div class="h-full rounded" style:background={index === 2 ? "var(--danger)" : index === 1 ? "var(--warning)" : "var(--accent)"} style:width={Math.max(0,Math.min(100,100*minutes/windowMinutes))+"%"}></div></div></div>
            {/each}
            <p class="footnote">Each bar uses the full reporting window. Planned and unplanned intervals may overlap.</p>
        </div>
        <details><summary>Raw report data</summary><DataTable {columns} {rows}/></details>
    {:else if rows.length}<DataTable {columns} {rows}/>{:else}<p>No records for this request.</p>{/if}</section>{/if}</div></div>
