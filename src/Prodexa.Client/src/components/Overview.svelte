<script>
    import { get } from "../lib/api.js";
    import Icon from "./Icon.svelte";
    let { revision, onnavigate } = $props();
    let summary = $state(null);
    let error = $state("");
    let busy = $state(false);
    let sourceId = $state("");
    let filter = $state("");
    let selected = $derived(summary?.sources.find(item => item.sourceSystem === sourceId));
    let sources = $derived((summary?.sources || []).filter(item => item.sourceSystem.toLowerCase().includes(filter.toLowerCase())));
    const stats = [["objects","Production objects"],["relations","Relationships"],["observations","Parameter observations"],["equipment","Equipment"],["downtimes","Downtime events"],["tasks","Production tasks"],["sourceRecords","Source revisions"],["mappingProfiles","Mapping profiles"]];

    $effect(() => {
        revision;
        const controller = new AbortController();
        busy = true;
        error = "";
        get("/storage-overview", {}, controller.signal).then(value => { if (!controller.signal.aborted) summary = value; }).catch(reason => { if (!controller.signal.aborted) error = reason.message; }).finally(() => { if (!controller.signal.aborted) busy = false; });
        return () => controller.abort();
    });
</script>
<div class="page-heading"><div><p class="eyebrow">STORAGE</p><h1>Overview</h1><p>Contents of the connected production data warehouse.</p></div><button class="secondary" disabled={busy} onclick={() => onnavigate("overview")}>Refresh</button></div>
<div class="workspace-split">
    <aside class="workspace-sidebar">
        <label class="mb-3">Filter sources<input type="search" bind:value={filter} placeholder="Filter source systems…"></label>
        <nav aria-label="Stored data sources">
            <button class:active={!sourceId} onclick={() => sourceId = ""}><Icon name="overview"/> All data <span class="ml-auto text-muted">{summary?.sourceRecords.toLocaleString() ?? "—"}</span></button>
        </nav>
        <div class="sidebar-divider"></div>
        <p class="sidebar-label">SOURCES {summary ? summary.sources.length : ""}</p>
        <nav aria-label="Source systems">
            {#each sources as source (source.sourceSystem)}
                <button class:active={sourceId === source.sourceSystem} onclick={() => sourceId = source.sourceSystem}><Icon name="database"/><span class="min-w-0 flex-1 break-all">{source.sourceSystem}</span><span class="text-xs text-muted">{source.count.toLocaleString()}</span></button>
            {:else}
                <p class="muted">{busy ? "Loading…" : "No matching sources."}</p>
            {/each}
        </nav>
    </aside>
    <div class="workspace-content">
        {#if error}<p class="error" role="alert">{error}</p>{/if}
        {#if selected}
            <section class="panel"><div class="section-heading"><Icon name="database"/><div><h2>{selected.sourceSystem}</h2><p>Accepted source revisions</p></div></div>
                <dl class="source-properties"><dt>Records</dt><dd>{selected.count.toLocaleString()}</dd><dt>Latest received (UTC)</dt><dd>{selected.latestReceivedAt}</dd><dt>Record types</dt><dd>{selected.recordTypes.length}</dd></dl>
            </section>
            <section class="panel"><h2>Records by type</h2><div class="table-scroll"><table><thead><tr><th>Record type</th><th>Accepted revisions</th></tr></thead><tbody>{#each selected.recordTypes as item (item.recordType)}<tr><td>{item.recordType}</td><td>{item.count.toLocaleString()}</td></tr>{/each}</tbody></table></div></section>
        {:else if summary}
            <section class="panel"><div class="section-heading"><Icon name="database"/><div><h2>Stored data</h2><p>Counts from PostgreSQL, not estimates or sample values.</p></div></div><div class="summary-grid">{#each stats as [key, title]}<div class="metric"><span>{title}</span><strong>{summary[key].toLocaleString()}</strong></div>{/each}</div></section>
            <section class="panel"><h2>Data sources</h2><p>Accepted source revisions, grouped by source system. This is not an import job log.</p><div class="table-scroll"><table><thead><tr><th>Source system</th><th>Records</th><th>Latest received (UTC)</th></tr></thead><tbody>{#each summary.sources as source (source.sourceSystem)}<tr><td>{source.sourceSystem}</td><td>{source.count.toLocaleString()}</td><td>{source.latestReceivedAt}</td></tr>{:else}<tr><td colspan="3" class="muted">No source records yet.</td></tr>{/each}</tbody></table></div></section>
        {:else if busy}<p role="status">Loading warehouse statistics…</p>{/if}
    </div>
</div>
