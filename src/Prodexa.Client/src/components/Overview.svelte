<script>
    import { get } from "../lib/api.js";
    import Icon from "./Icon.svelte";
    let { revision, onnavigate } = $props();
    let summary = $state(null);
    let error = $state("");
    let busy = $state(false);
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
    <aside class="workspace-sidebar"><p class="sidebar-label">WORKSPACE</p><nav aria-label="Overview shortcuts"><button onclick={() => onnavigate("objects")}><Icon name="objects"/> Production objects</button><button onclick={() => onnavigate("model")}><Icon name="model"/> Data model</button><button onclick={() => onnavigate("import")}><Icon name="import"/> New import</button><button onclick={() => onnavigate("analytics")}><Icon name="analytics"/> Analytics</button></nav><div class="sidebar-divider"></div><p class="sidebar-label">STORAGE</p><p class="sidebar-file">PostgreSQL · Apache AGE</p></aside>
    <div class="workspace-content">
        {#if error}<p class="error" role="alert">{error}</p>{/if}
        {#if summary}
            <section class="panel"><div class="section-heading"><Icon name="database"/><div><h2>Stored data</h2><p>Counts from PostgreSQL, not estimates or sample values.</p></div></div><div class="summary-grid">{#each stats as [key, title]}<div class="metric"><span>{title}</span><strong>{summary[key].toLocaleString()}</strong></div>{/each}</div></section>
            <section class="panel"><h2>Data sources</h2><p>Accepted source revisions, grouped by source system. This is not an import job log.</p><div class="table-scroll"><table><thead><tr><th>Source system</th><th>Records</th><th>Latest received (UTC)</th></tr></thead><tbody>{#each summary.sources as source (source.sourceSystem)}<tr><td>{source.sourceSystem}</td><td>{source.count.toLocaleString()}</td><td>{source.latestReceivedAt}</td></tr>{:else}<tr><td colspan="3" class="muted">No source records yet.</td></tr>{/each}</tbody></table></div></section>
        {:else if busy}<p role="status">Loading warehouse statistics…</p>{/if}
    </div>
</div>
