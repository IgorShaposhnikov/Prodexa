<script>
    import { get } from "../lib/api.js";
    import DataTable from "./DataTable.svelte";
    const reports = ["Production tasks", "Equipment downtime", "Material consumption"];
    let report = $state(1);
    let equipment = $state("");
    let start = $state("");
    let end = $state("");
    let asOf = $state("");
    let result = $state(null);
    let error = $state("");
    let busy = $state(false);
    let rows = $derived(result == null ? [] : Array.isArray(result) ? result : [result]);
    let columns = $derived([...new Set(rows.flatMap(row => Object.keys(row)))]);
    const number = value => Number(value).toLocaleString(undefined,{maximumFractionDigits:2});
    let windowMinutes = $derived(result && report === 1 ? (Date.parse(result.periodEnd)-Date.parse(result.periodStart))/60000 : 0);
    let downtimeBars = $derived(result && report === 1 ? [["Total downtime",result.downtimeMinutes],["Planned",result.plannedDowntimeMinutes],["Unplanned",result.unplannedDowntimeMinutes]] : []);

    async function run(event) {
        event.preventDefault();
        busy = true; error = ""; result = null;
        try {
            if (report === 1) {
                if (start >= end) throw new Error("The end must be later than the start.");
                result = await get("/equipment/" + encodeURIComponent(equipment.trim()) + "/downtime", { periodStart: new Date(start + "Z").toISOString(), periodEnd: new Date(end + "Z").toISOString() });
            } else {
                result = await get(report === 0 ? "/production/overdue-tasks" : "/materials/consumption-variance", { asOf: new Date(asOf + "Z").toISOString() });
            }
        } catch (reason) { error = reason.message; }
        finally { busy = false; }
    }
</script>
<div class="page-heading"><div><p class="eyebrow">REPORTS</p><h1>Analytics</h1><p>Run the existing production, equipment and material calculations.</p></div></div>
<div class="workspace-split"><aside class="workspace-sidebar"><p class="sidebar-label">REPORTS</p><nav aria-label="Reports">{#each reports as item, i}<button class:active={report === i} disabled={busy} onclick={() => { report = i; result = null; error = ""; }}>{item}</button>{/each}</nav></aside>
<div class="workspace-content"><section class="panel"><h2>{reports[report]}</h2><form class="fields-grid" onsubmit={run}>{#if report === 1}<label>Equipment ID<input required bind:value={equipment} placeholder="s_1"></label><label>Period start (UTC)<input required type="datetime-local" bind:value={start}></label><label>Period end (UTC)<input required type="datetime-local" bind:value={end}></label>{:else}<label>As of (UTC)<input required type="datetime-local" bind:value={asOf}></label>{/if}<div class="self-end"><button class="primary" disabled={busy}>Run report</button></div></form>{#if report === 1}<p class="footnote">Availability is calculated over the full reporting window. It is not OEE.</p>{/if}{#if error}<p class="error" role="alert">{error}</p>{/if}</section>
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
