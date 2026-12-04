<script>
    import { layout } from "../lib/graph.mjs";
    let { graph, relationTypes, onselect } = $props();
    let drawing = $derived(layout(graph));
    let zoom = $state(1);
    let viewport;
    function reset() { zoom = 1; viewport?.scrollTo(0,0); }
</script>

<div class="mb-2 flex items-center justify-end gap-2">
    <button class="secondary" aria-label="Zoom out" disabled={zoom <= .5} onclick={() => zoom = Math.max(.5, zoom - .25)}>−</button>
    <span class="text-muted">{Math.round(zoom * 100)}%</span>
    <button class="secondary" aria-label="Zoom in" disabled={zoom >= 2} onclick={() => zoom = Math.min(2, zoom + .25)}>+</button>
    <button class="secondary" onclick={reset}>Reset view</button>
</div>
<div bind:this={viewport} class="graph-surface max-h-[65vh] overflow-auto rounded-md border border-line" role="region" aria-label="Scrollable production graph">
    <svg width={drawing.width * zoom} height={drawing.height * zoom} class="mx-auto block max-w-none" viewBox={"0 0 " + drawing.width + " " + drawing.height} aria-label="Production relationships" role="group">
        <defs>
            <marker id="graph-arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0 0 L8 4 L0 8 Z" fill="var(--graph-edge)"/></marker>
        </defs>
        {#each drawing.edges as edge (edge.id)}
            <path d={edge.path} fill="none" stroke="var(--graph-edge)" stroke-width="1.5" marker-end="url(#graph-arrow)">
                <title>{relationTypes[edge.relationTypeId] || edge.relationTypeId}: {edge.fromObjectId} → {edge.toObjectId}</title>
            </path>
        {/each}
        {#each drawing.nodes as item (item.id)}
            <g transform={"translate(" + item.x + " " + item.y + ")"} role="button" tabindex="0" aria-label={"Explore " + item.name + ", " + item.id} onclick={() => onselect(item.id)} onkeydown={event => {
                if (event.key === "Enter" || event.key === " ") {
                    event.preventDefault();
                    onselect(item.id);
                }
            }} class="cursor-pointer">
                <rect x="-82" y="-28" width="164" height="56" rx="8" fill={item.id === graph.rootId ? "var(--selected)" : "var(--surface)"} stroke={item.id === graph.rootId ? "var(--accent)" : "var(--line)"} stroke-width={item.id === graph.rootId ? 2 : 1.3}/>
                <text text-anchor="middle" y="-5" font-size="12" font-weight="600" fill="var(--ink)">{item.name.length > 24 ? item.name.slice(0, 23) + "…" : item.name}</text>
                <text text-anchor="middle" y="13" font-size="10" fill="var(--muted)">{item.id.length > 26 ? item.id.slice(0, 25) + "…" : item.id}</text>
                <title>{item.name} · {item.id}</title>
            </g>
        {/each}
    </svg>
</div>
<p class="mt-2 text-xs text-muted">Arrows show the original direction. Select a vertex to explore it. Parallel links are listed individually below.</p>
<div class="mt-3 overflow-x-auto">
    <table class="w-full text-sm">
        <thead><tr><th>From</th><th>Relationship</th><th>To</th></tr></thead>
        <tbody>
            {#each graph.relations as edge (edge.id)}
                <tr>
                    <td><button class="link" onclick={() => onselect(edge.fromObjectId)}>{edge.fromObjectId}</button></td>
                    <td>{relationTypes[edge.relationTypeId] || edge.relationTypeId}</td>
                    <td><button class="link" onclick={() => onselect(edge.toObjectId)}>{edge.toObjectId}</button></td>
                </tr>
            {:else}
                <tr><td colspan="3" class="text-muted">No relationships in this neighborhood.</td></tr>
            {/each}
        </tbody>
    </table>
</div>
