<script>
    import { get, readResponse } from "../lib/api.js";
    import Select from "./Select.svelte";
    const types = [{ label: "Object types", path: "/object-types", target: "ObjectType" }, { label: "Relation types", path: "/relation-types", target: "RelationType" }, { label: "Parameter definitions", path: "/parameter-definitions", target: "ParameterDefinition" }];
    let index = $state(0);
    let rows = $state([]);
    let offset = $state(0);
    let more = $state(false);
    let error = $state("");
    let busy = $state(false);
    let id = $state("");
    let name = $state("");
    let valueKind = $state("Number");
    let unitId = $state("");
    let refresh = $state(0);

    $effect(() => {
        refresh;
        const path = types[index].path;
        const start = offset;
        const controller = new AbortController();
        busy = true;
        error = "";
        get(path, { offset: start, limit: 51 }, controller.signal).then(value => {
            if (controller.signal.aborted) return;
            rows = value.slice(0, 50);
            more = value.length > 50;
        }).catch(reason => { if (!controller.signal.aborted) error = reason.message; }).finally(() => { if (!controller.signal.aborted) busy = false; });
        return () => controller.abort();
    });

    async function register(event) {
        event.preventDefault();
        busy = true;
        error = "";
        try {
            const data = { id: id.trim(), name: name.trim() };
            if (index === 2) {
                data.valueKind = valueKind;
                if (valueKind === "Number" && unitId.trim()) data.unitId = unitId.trim();
            }
            const response = await fetch("/api/import/records", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ sourceSystem: "PRODEXA-CATALOG", records: [{ recordType: types[index].target, sourceRecordId: data.id, sourceRevision: "1", data }] }) });
            await readResponse(response);
            id = ""; name = ""; unitId = ""; refresh++;
        } catch (reason) { error = reason.message; }
        finally { busy = false; }
    }
</script>
<div class="page-heading"><div><p class="eyebrow">SCHEMA</p><h1>Data model</h1><p>Register categories, relationship semantics and typed parameters as data.</p></div></div>
<div class="workspace-split">
    <aside class="workspace-sidebar"><p class="sidebar-label">DEFINITIONS</p><nav aria-label="Model definitions">{#each types as item, i}<button class:active={index === i} disabled={busy} onclick={() => { index = i; offset = 0; rows = []; }}>{item.label}</button>{/each}</nav></aside>
    <div class="workspace-content"><section class="panel"><h2>{types[index].label}</h2>{#if error}<p class="error" role="alert">{error}</p>{/if}<div class="table-scroll"><table><thead><tr><th>ID</th><th>Name</th>{#if index === 2}<th>Value kind</th><th>Unit</th>{/if}</tr></thead><tbody>{#each rows as item (item.id)}<tr><td>{item.id}</td><td>{item.name}</td>{#if index === 2}<td>{item.valueKind}</td><td>{item.unitId || "—"}</td>{/if}</tr>{:else}<tr><td colspan={index === 2 ? 4 : 2}>{busy ? "Loading…" : "No definitions."}</td></tr>{/each}</tbody></table></div><div class="actions"><button class="secondary" disabled={busy || offset === 0} onclick={() => offset -= 50}>Previous</button><button class="secondary" disabled={busy || !more} onclick={() => offset += 50}>Next</button><button class="secondary" disabled={busy} onclick={() => refresh++}>Refresh</button></div></section>
    <section class="panel"><h2>Register definition</h2><p>Creates an immutable definition through the provenance-aware import API.</p><form onsubmit={register} class="fields-grid"><label>Identifier<input required maxlength="100" bind:value={id}></label><label>Name<input required maxlength="200" bind:value={name}></label>{#if index === 2}<label>Value kind<Select label="Value kind" bind:value={valueKind} options={["Number","Text","Boolean","DateTime"].map(value=>({value,label:value}))}/></label>{#if valueKind === "Number"}<label>Unit (optional)<input maxlength="50" bind:value={unitId}></label>{/if}{/if}<div class="self-end"><button class="primary" disabled={busy}>Register</button></div></form></section></div>
</div>
