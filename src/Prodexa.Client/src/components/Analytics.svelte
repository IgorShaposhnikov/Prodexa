<script>
    import { get } from "../lib/api.js";
    import Select from "./Select.svelte";
    import UtcDateField from "./UtcDateField.svelte";
    import { untrack } from "svelte";
    import DataTable from "./DataTable.svelte";
    const reports = ["Production tasks", "Equipment downtime", "Material consumption"];
    let report = $state(1);
    let equipment = $state("");
    let comparison = $state("");
    let compared = $state(null);
    let trend = $state([]);
    let trendBusy = $state(false);
    let trendError = $state("");
    let generation = 0;

    function invalidate() {
        generation++;
        result = null;
        compared = null;
        trend = [];
        trendError = "";
        trendBusy = false;
    }
    let { active = true, initialSource = "" } = $props();
    let filtersExpanded = $state(true);
    let source = $state("");
    let datasetId = $state("");
    let datasets = $state([]);
    let sources = $state([]);
    let coverage = $state([]);
    let loading = $state(false);
    const minute = value => new Date(value).toISOString().slice(0,16);

    function selectEquipment(value) {
        equipment = value;
        if (comparison === equipment) comparison = "";
        invalidate();
        const item = coverage.find(row => row.equipmentId === value);
        start = item ? minute(item.firstAt) : "";
        end = item?.lastAt ? minute(Math.ceil(Date.parse(item.lastAt)/60000)*60000) : "";
    }

    async function refresh() {
        loading = true;
        error = "";
        invalidate();
        try {
            sources = (await get("/storage-overview")).sources;
            datasets = source ? await get("/explorer/datasets",{sourceSystem:source}) : [];
            if (!datasets.some(item=>item.datasetId===datasetId)) datasetId = "";
            coverage = await get("/equipment/coverage",{sourceSystem:source,datasetId});
            if (!coverage.some(item => item.equipmentId === comparison)) comparison = "";
            selectEquipment(coverage.some(item => item.equipmentId === equipment) ? equipment : coverage[0]?.equipmentId || "");
        } catch (reason) { error = reason.message; }
        finally { loading = false; }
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
                refresh();
            });
        }
    });

    function preset(days) {
        const item = coverage.find(row => row.equipmentId === equipment);
        if (!item?.lastAt) return;
        start = minute(item.firstAt);
        const last = Math.ceil(Date.parse(item.lastAt)/60000)*60000;
        end = minute(days ? Math.min(last,Date.parse(start+"Z")+days*86400000) : last);
        invalidate();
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

    async function loadTrend() {
        if (!result || report !== 1) return;
        const current = generation;
        trendBusy = true;
        trendError = "";
        try {
            const data = await get("/equipment/" + encodeURIComponent(result.equipmentId) + "/trend",{periodStart:result.periodStart,periodEnd:result.periodEnd,sourceSystem:source,datasetId,buckets:12});
            if (current === generation) trend = data;
        } catch (reason) { if (current === generation) trendError = reason.message; }
        finally { if (current === generation) trendBusy = false; }
    }

    async function run(event) {
        event.preventDefault();
        busy = true; error = ""; invalidate();
        const current = generation;
        try {
            if (report === 1) {
                if (!equipment || !start || !end || start >= end) throw new Error("The end must be later than the start.");
                const params = {periodStart:utc(start),periodEnd:utc(end),sourceSystem:source,datasetId};
                const primary = await get("/equipment/" + encodeURIComponent(equipment) + "/downtime",params);
                const secondary = comparison ? await get("/equipment/" + encodeURIComponent(comparison) + "/downtime",params) : null;
                if (current !== generation) return;
                result = primary;
                compared = secondary;
            } else {
                result = await get(report === 0 ? "/production/overdue-tasks" : "/materials/consumption-variance", { asOf: utc(asOf) });
            }
        } catch (reason) { error = reason.message; }
        finally { busy = false; }
    }
</script>
<div class="page-heading"><div><p class="eyebrow">REPORTS</p><h1>Analytics</h1><p>Run the existing production, equipment and material calculations.</p></div></div>
<div class="workspace-split"><aside class="workspace-sidebar"><p class="sidebar-label">REPORTS</p><nav aria-label="Reports">{#each reports as item, i}<button class:active={report === i} disabled={busy} onclick={() => { report = i; invalidate(); error = ""; }}>{item}</button>{/each}</nav></aside>
<div class="workspace-content"><section class="panel"><div class="flex flex-wrap items-center justify-between gap-2"><div class="min-w-0"><h2>{reports[report]}</h2>{#if !filtersExpanded}<p class="break-words text-xs">{report === 1 ? [source || "All sources", datasetId || "All datasets", equipment || "No equipment", comparison ? "vs " + comparison : "", start + " — " + end].filter(Boolean).join(" · ") : asOf}</p>{/if}</div><button type="button" class="secondary inline-flex items-center gap-2" aria-expanded={filtersExpanded} aria-controls="analytics-filters" onclick={() => filtersExpanded = !filtersExpanded}>{filtersExpanded ? "Hide filters" : "Show filters"}<svg viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true" class={"motion-safe:transition-transform " + (filtersExpanded ? "rotate-180" : "")}><path d="m4 6 4 4 4-4"/></svg></button></div><div id="analytics-filters" hidden={!filtersExpanded}><form class="grid grid-cols-1 gap-2 my-2 min-[681px]:grid-cols-2 xl:grid-cols-4" novalidate onsubmit={run}>{#if report === 1}<label>Source<Select label="Analytics source" bind:value={source} options={[{value:"",label:"All sources"},...sources.map(item=>({value:item.sourceSystem,label:item.sourceSystem}))]} onchange={() => {datasetId="";refresh();}} disabled={busy || loading}/></label><label>Dataset<Select label="Analytics dataset" bind:value={datasetId} options={[{value:"",label:"All records (including unassigned)"},...datasets.map(item=>({value:item.datasetId,label:item.datasetId+" · "+item.recordCount+" revisions"}))]} onchange={refresh} disabled={busy || loading || !source}/></label><label>Equipment ID<Select label="Equipment ID" bind:value={() => equipment,selectEquipment} options={coverage.map(item=>({value:item.equipmentId,label:item.equipmentId}))} disabled={busy || loading}/></label><label>Compare with<Select label="Compare equipment" bind:value={comparison} options={[{value:"",label:"No comparison"},...coverage.filter(item=>item.equipmentId!==equipment).map(item=>({value:item.equipmentId,label:item.equipmentId}))]} onchange={invalidate} disabled={busy || loading}/></label><UtcDateField label="Period start (UTC)" bind:value={() => start,value => {start=value;invalidate();}}/><UtcDateField label="Period end (UTC)" bind:value={() => end,value => {end=value;invalidate();}}/>{:else}<p class="footnote">This report uses the integrated warehouse without dataset filtering.</p><UtcDateField label="As of (UTC)" bind:value={() => asOf,value => {asOf=value;invalidate();}}/>{/if}{#if report === 1}<div class="flex flex-wrap items-center gap-2 self-end min-[681px]:col-span-2">{#each [[1,"First day"],[7,"First week"],[30,"First 30 days"],[0,"All observed dates"]] as [days,label]}<button type="button" class="secondary h-8" onclick={() => preset(days)} disabled={busy || loading || !equipment}>{label}</button>{/each}</div>{/if}<div class="flex flex-wrap items-center gap-2 self-end min-[681px]:col-span-2 xl:col-span-4">{#if report === 1}<button type="button" class="secondary h-8" onclick={refresh} disabled={busy || loading}>Refresh available data</button>{/if}<button type="submit" class="primary inline-flex h-8 items-center gap-2" aria-busy={busy} disabled={busy || loading || (report === 1 ? !equipment || !start || !end : !asOf)}>{#if busy}<span aria-hidden="true" class="size-3.5 rounded-full border-2 border-current border-r-transparent motion-safe:animate-spin"></span>{/if}{busy ? "Running…" : "Run report"}</button></div></form>{#if report === 1}{#if !coverage.length && !loading}<p class="notice">No downtime events for this source or dataset. Import data or choose another source.</p>{/if}<p class="footnote">Observed event bounds are not a production calendar. Availability is calculated over the full reporting window. It is not OEE.</p>{/if}</div>{#if error}<p class="error" role="alert">{error}</p>{/if}</section>
{#if result !== null}<section class="panel"><h2>Report result</h2>
    {#if report === 1}
        <p>{result.equipmentId} · {result.periodStart} — {result.periodEnd}</p><p class="footnote">{source || "All sources"} · {datasetId || "All records (including unassigned)"}</p>
        <div class="summary-grid"><div class="metric"><span>Availability</span><strong>{number(result.availabilityPercent)}%</strong></div><div class="metric"><span>Downtime (min)</span><strong>{number(result.downtimeMinutes)}</strong></div><div class="metric"><span>Downtime events</span><strong>{result.eventCount}</strong></div><div class="metric"><span>Window (min)</span><strong>{number(windowMinutes)}</strong></div></div>
        <div class="mt-5 grid gap-4" aria-label="Downtime breakdown"><h3>Downtime breakdown</h3>
            {#each downtimeBars as [label,minutes],index}
                <div><div class="mb-1 flex flex-wrap justify-between gap-2"><span>{label}</span><strong>{number(minutes)} min</strong></div><div class="h-3 overflow-hidden rounded bg-[var(--control)]" role="meter" aria-label={label} aria-valuemin="0" aria-valuemax={windowMinutes} aria-valuenow={Number(minutes)}><div class="h-full rounded motion-safe:transition-[width] motion-safe:duration-300" style:background={index === 2 ? "var(--danger)" : index === 1 ? "var(--warning)" : "var(--accent)"} style:width={Math.max(0,Math.min(100,100*minutes/windowMinutes))+"%"}></div></div></div>
            {/each}
            <p class="footnote">Each bar uses the full reporting window. Planned and unplanned intervals may overlap.</p>
        </div>
        {#if compared}
            <div class="mt-5 grid gap-3"><h3>Equipment comparison</h3><p class="footnote">Same reporting window, source and dataset filter. Missing events do not prove equipment was operating.</p>
                {#each [result,compared] as item}
                    <div class="rounded border border-line p-3"><div class="flex flex-wrap justify-between gap-2"><strong class="break-all">{item.equipmentId}</strong><span>{number(item.availabilityPercent)}%</span></div><div class="mt-2 h-3 overflow-hidden rounded bg-[var(--control)]" role="meter" aria-label={item.equipmentId+" availability"} aria-valuemin="0" aria-valuemax="100" aria-valuenow={item.availabilityPercent}><div class="h-full bg-brand motion-safe:transition-[width] motion-safe:duration-300" style:width={item.availabilityPercent+"%"}></div></div><p class="mt-1">{number(item.downtimeMinutes)} min downtime · {item.eventCount} events</p></div>
                {/each}
            </div>
        {/if}
        <div class="mt-5 grid gap-3"><div class="section-heading"><div><h3>Downtime trend</h3><p>12 equal-duration intervals across the selected window (UTC).</p></div><button class="secondary" onclick={loadTrend} disabled={busy || trendBusy}>{trendBusy ? "Loading…" : "Load trend"}</button></div>
            {#if trendError}<p class="error" role="alert">{trendError}</p>{/if}
            {#if trend.length}
                <div class="mt-2.5 overflow-x-auto rounded border border-[var(--line)]"><svg viewBox="0 0 720 230" class="block w-full min-w-[420px]" role="img" aria-label="Downtime minutes by reporting interval">
                    {#each [0,.25,.5,.75,1] as fraction}
                        <line x1="55" x2="710" y1={190-170*fraction} y2={190-170*fraction} stroke="var(--line)"/>
                        <text x="48" y={194-170*fraction} text-anchor="end" fill="var(--muted)" font-size="10">{number(Math.max(1,...trend.map(item=>item.downtimeMinutes))*fraction)}</text>
                    {/each}
                    {#each trend as item,index}
                        <rect x={60+index*54} y={190-170*item.downtimeMinutes/Math.max(1,...trend.map(row=>row.downtimeMinutes))} width="40" height={170*item.downtimeMinutes/Math.max(1,...trend.map(row=>row.downtimeMinutes))} rx="2" fill="var(--accent)"><title>{item.periodStart} — {item.periodEnd}: {number(item.downtimeMinutes)} min</title></rect>
                        <text x={80+index*54} y="207" text-anchor="middle" fill="var(--muted)" font-size="10">{index+1}</text>
                    {/each}
                </svg></div>
                <details><summary>Interval values (UTC)</summary><DataTable columns={["periodStart","periodEnd","downtimeMinutes","availabilityPercent","eventCount"]} rows={trend}/></details>
                <p class="footnote">Events crossing interval boundaries may appear in several buckets; event counts must not be summed.</p>
            {/if}
        </div>
        <details><summary>Raw report data</summary><DataTable {columns} {rows}/></details>
    {:else if rows.length}<DataTable {columns} {rows}/>{:else}<p>No records for this request.</p>{/if}</section>{/if}</div></div>
