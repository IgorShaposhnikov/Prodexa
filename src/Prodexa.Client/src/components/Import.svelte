<script>
    import { onMount, tick } from "svelte";
    import { readResponse } from "../lib/api.js";
    import { readCsvSample } from "../lib/csv-sample.mjs";
    import { normalizeMapping, readSourcePackage, signature, parseMappingJson, compatibleMapping, suggestedProfiles } from "../lib/mapping.mjs";
    import DataTable from "./DataTable.svelte";
    import MappingEditor from "./MappingEditor.svelte";
    import Icon from "./Icon.svelte";
    import Select from "./Select.svelte";
    import ColumnMapping from "./ColumnMapping.svelte";

    let { onnavigate } = $props();
    let targets = $state([]);
    let sources = $state([]);
    let profiles = $state([]);
    let sourceId = $state("");
    let sourceFilter = $state("");
    let sourceName = $state("");
    let newSourceId = $state("");
    let addingSource = $state(false);
    let view = $state("import");
    let queue = $state([]);
    let drafts = $state([]);
    let editing = $state(null);
    let editorOpen = $state(false);
    let columnDirty = $state(false);
    let columnInitial = $state([]);
    let columnEditorVersion = $state(0);
    let editorIndex = $state(-1);
    let packageText = $state("");
    let packageOpen = $state(false);
    let jsonFile = $state();
    let columns = $state([]);
    let rows = $state([]);
    let catalog = $state({});
    let catalogWorker;
    let catalogStatus = $state("");
    let file = $state(null);
    let fileInput = $state();
    let dragDepth = $state(0);
    let columnFilter = $state("");
    let fileName = $state("");
    let fileInfo = $state("UTF-8, comma separated · up to 75 MB");
    let datasetId = $state("");
    let busy = $state(false);
    let importing = $state(false);
    let status = $state("Connecting…");
    let message = $state("");
    let failed = $state(false);
    let toast = $state(null);
    let results = $state([]);
    let validation = $state([]);
    let history = $state([]);
    let historyOffset = $state(0);
    let historyMore = $state(false);

    let selectedSource = $derived(sources.find(item => item.id === sourceId));
    let filteredSources = $derived(sources.filter(item => (item.id + " " + item.name).toLowerCase().includes(sourceFilter.toLowerCase())));
    let filteredColumns = $derived(columns.filter(column => column.toLowerCase().includes(columnFilter.toLowerCase())));
    let sourceProfiles = $derived(profiles.filter(item => item.sourceSystem === sourceId));
    let available = $derived([...sourceProfiles.filter(item => !drafts.some(draft => draft.id === item.id)), ...drafts.filter(item => item.sourceSystem === sourceId)]);
    let chosen = $derived(queue.map(id => available.find(item => item.id === id)).filter(Boolean));

    function notify(text, error = false) {
        message = text;
        failed = error;
        if (error || text === "Import completed for all selected mappings.") toast = {text,error};
    }
    async function request(path, init = {}) { return readResponse(await fetch("/api/import" + path, init), path === "/mappings" ? parseMappingJson : JSON.parse); }
    function jsonRequest(body) { return { method:"POST", headers:{"Content-Type":"application/json"}, body:JSON.stringify(body) }; }
    async function action(callback) {
        if (busy) return;
        busy = true;
        toast = null;
        try { await callback(); }
        catch (error) { notify(error.message || String(error), true); }
        finally { busy = false; }
    }

    async function initialize() {
        await action(async () => {
            [targets, profiles, sources] = await Promise.all([request("/targets"), request("/mappings"), request("/sources")]);
            status = "API connected";
        });
        if (!targets.length) status = "API unavailable";
    }

    function restoreProfiles() {
        if (!file || !sourceId) return;
        queue = suggestedProfiles(profiles.filter(item => item.sourceSystem === sourceId), targets, columns);
        restoreColumnEditor();
    }

    function restoreColumnEditor() {
        columnInitial = $state.snapshot(chosen);
        columnEditorVersion++;
        columnDirty = false;
    }

    function canReplaceColumns() {
        return !columnDirty || window.confirm("Discard unapplied column mapping changes?");
    }

    function selectSource(id) {
        if (id === sourceId) return;
        if (!canReplaceColumns()) return;
        sourceId = id;
        queue = [];
        restoreProfiles();
        restoreColumnEditor();
        validation = []; results = []; history = []; historyOffset = 0; historyMore = false;
        editorOpen = false; view = "import"; addingSource = false; packageOpen = false;
        notify("Selected source: " + id);
    }

    async function registerSource(event) {
        event.preventDefault();
        await action(async () => {
            const item = await request("/sources", jsonRequest({ id:newSourceId.trim(), name:sourceName.trim() || newSourceId.trim() }));
            sources = [...sources.filter(source => source.id !== item.id), item];
            selectSource(item.id);
            addingSource = false; newSourceId = ""; sourceName = "";
        });
    }

    function restoreColumnEditorCheckbox(id) {
        const input = [...document.querySelectorAll("input[data-profile-id]")].find(item => item.dataset.profileId === id);
        if (input) input.checked = queue.includes(id);
    }

    function toggle(id, checked) {
        if (!canReplaceColumns()) { restoreColumnEditorCheckbox(id); return; }
        const selected = available.find(item => item.id === id);
        queue = checked ? [...queue.filter(item => item !== id && (!file || available.find(profile => profile.id === item)?.target !== selected?.target)), id] : queue.filter(item => item !== id);
        orderDependencies();
        if (file) restoreColumnEditor();
        validation = []; results = [];
    }

    function orderDependencies() {
        const equipment = queue.findIndex(id => available.find(item => item.id === id)?.target === "Equipment");
        const downtime = queue.findIndex(id => available.find(item => item.id === id)?.target === "Downtime");
        if (equipment > downtime && downtime >= 0) {
            const next = [...queue];
            next.splice(downtime, 0, next.splice(equipment, 1)[0]);
            queue = next;
        }
    }

    function move(index, direction) {
        const next = [...queue];
        [next[index], next[index+direction]] = [next[index+direction],next[index]];
        queue = next; validation = []; results = [];
    }

    function openEditor(item = null, copy = false) {
        editing = item ? { ...$state.snapshot(item), ...(copy ? { id:item.id + "-copy", name:item.name + " (copy)" } : {}) } : null;
        editorIndex = item && !copy ? drafts.findIndex(draft => draft.id === item.id) : -1;
        editorOpen = true;
        notify("");
    }

    function acceptMapping(item) {
        if (profiles.some(profile => profile.id === item.id)) throw new Error("That profile is already saved. Choose a new ID.");
        if (drafts.some((draft,index) => draft.id === item.id && index !== editorIndex)) throw new Error("A draft already has this ID.");
        if (editorIndex >= 0) {
            const old = drafts[editorIndex].id;
            drafts = drafts.map((draft,index) => index === editorIndex ? item : draft);
            queue = queue.map(id => id === old ? item.id : id);
        } else drafts = [...drafts,item];
        if (!queue.includes(item.id)) queue = [...queue,item.id];
        editorOpen = false; validation = []; results = [];
        notify("Mapping added to the import plan. It is not saved yet.");
    }

    function acceptColumns(items, previousIds = []) {
        const changed = [];
        for (const item of items) {
            const saved = profiles.find(profile => profile.id === item.id);
            if (saved && (saved.sourceSystem !== item.sourceSystem || saved.target !== item.target)) {
                throw new Error("Profile ID belongs to another source or entity.");
            }
            if (drafts.some(profile => profile.id === item.id && !previousIds.includes(profile.id))) {
                throw new Error("Profile ID is already in use.");
            }
            if (!saved || signature(normalizeMapping(saved,targets,sourceId)) !== signature(item)) changed.push(item);
        }
        const replaced = new Set([...previousIds, ...items.map(item => item.id)]);
        drafts = [...drafts.filter(profile => !replaced.has(profile.id)), ...changed];
        queue = items.map(item => item.id);
        orderDependencies();
        columnDirty = false;
        validation = []; results = []; toast = null;
        notify("Mapping changes applied. Validate the import plan before saving or importing.");
        return items;
    }

    function removeDraft(id) {
        if (!canReplaceColumns()) return;
        drafts = drafts.filter(item => item.id !== id);
        queue = queue.filter(item => item !== id);
        restoreColumnEditor();
    }

    function exportMapping(item) {
        const url = URL.createObjectURL(new Blob([JSON.stringify(item,null,2)+"\n"],{type:"application/json"}));
        const link = document.createElement("a");
        link.href = url; link.download = item.id + ".json"; link.click();
        setTimeout(() => URL.revokeObjectURL(url),1000);
    }

    async function loadPackage() {
        await action(async () => {
            if (!canReplaceColumns()) return;
            columnDirty = false;
            const data = readSourcePackage(packageText);
            const id = data.source?.id || sourceId || data.mappings[0]?.sourceSystem;
            if (!id || typeof id !== "string") throw new Error("Choose a source or include a source namespace in JSON.");
            if (!data.mappings.length) throw new Error("No mappings in JSON.");
            const items = data.mappings.map(item => normalizeMapping(item, targets, id));
            if (new Set(items.map(item => item.id)).size !== items.length) throw new Error("Duplicate profile IDs in JSON.");
            for (const item of items) {
                const existing = [...profiles,...drafts].find(profile => profile.id === item.id);
                if (existing && signature(normalizeMapping(existing,targets,id)) !== signature(item)) throw new Error("Profile ID '" + item.id + "' already exists with different rules. Use the saved profile or choose a new ID.");
            }
            if (sourceId && id !== sourceId && !data.source) throw new Error("Mapping belongs to " + id + ". Select that source first.");
            if (!sources.some(item => item.id === id)) {
                const item = await request("/sources",jsonRequest({id,name:data.source?.name || id}));
                sources = [...sources,item];
            }
            selectSource(id);
            for (const item of items) {
                if (![...profiles,...drafts].some(profile => profile.id === item.id)) drafts = [...drafts,item];
            }
            // Loading a package selects precisely its profiles, in the declared order.
            queue = items.map(item => item.id);
            restoreColumnEditor();
            packageOpen = false; packageText = ""; validation = []; results = []; editorOpen = false; view = "import";
            notify(items.length + " mapping(s) loaded. " + (file ? "Validate the import plan." : "Choose the CSV file and validate the import plan."));
            await tick();
            document.getElementById("import-plan")?.scrollIntoView({block:"start"});
        });
    }

    async function chooseJson(event) {
        const selected = event.currentTarget.files[0];
        event.currentTarget.value = "";
        if (!selected) return;
        if (selected.size > 1_048_576) { notify("Mapping JSON must be no larger than 1 MiB.",true); return; }
        try { packageText = await selected.text(); }
        catch (error) { notify(error.message,true); }
    }

    async function example() {
        await action(async () => {
            const response = await fetch("/examples/piade-source.json");
            if (!response.ok) throw new Error("Example package is unavailable.");
            packageText = await response.text();
            packageOpen = true;
        });
    }

    function isFileDrag(event) {
        return Array.from(event.dataTransfer?.types || []).includes("Files");
    }

    function dragEnter(event) {
        if (!isFileDrag(event)) return;
        event.preventDefault();
        if (!busy) dragDepth++;
    }

    function dragOver(event) {
        if (!isFileDrag(event)) return;
        event.preventDefault();
        event.dataTransfer.dropEffect = busy ? "none" : "copy";
    }

    function dragLeave() {
        dragDepth = Math.max(0, dragDepth - 1);
    }

    function preventFileNavigation(event) {
        if (isFileDrag(event)) event.preventDefault();
    }

    function dropFile(event) {
        event.preventDefault();
        dragDepth = 0;
        if (busy) return;

        const files = event.dataTransfer?.files;
        if (files?.length !== 1) {
            notify("Drop one CSV file at a time.", true);
            return;
        }

        if (fileInput) fileInput.value = "";
        loadFile(files[0]);
    }

    function chooseFile(event) {
        const selected = event.currentTarget.files[0];
        event.currentTarget.value = "";
        if (selected) loadFile(selected);
    }

    async function loadFile(selected) {
        if (!selected || busy || !canReplaceColumns()) return;
        if (!/\.csv$/i.test(selected.name)) {
            notify("Choose a CSV file (.csv).", true);
            return;
        }
        if (!selected.size || selected.size > 75_000_000) {
            notify("Choose a nonempty CSV no larger than 75 MB.", true);
            return;
        }

        await action(async () => {
            catalogWorker?.terminate();
            catalog = {};
            catalogStatus = "";
            file = null;
            columns = [];
            rows = [];
            results = [];
            validation = [];
            fileName = selected?.name || "";
            fileInfo = selected ? (selected.size / 1_000_000).toFixed(2) + " MB · local file" : "UTF-8, comma separated · up to 75 MB";
            const sample = await readCsvSample(selected);
            file = selected;
            columns = sample.columns;
            rows = sample.rows;
            scanValues(selected);
            columnFilter = "";
            if (!sourceId && !sources.length && !packageOpen) addingSource = true;
            if (!queue.length) restoreProfiles();
            else queue = queue.filter(id => available.some(item => item.id === id && compatibleMapping(item,targets,columns)));
            restoreColumnEditor();
            datasetId = selected.name.replace(/\.csv$/i, "").slice(0, 100);
            notify("CSV header and sample read locally. " + (sourceId ? "Select the profiles that should process this file." : "Choose its data source."));
        });
    }


    function scanValues(selected) {
        catalogStatus = "Scanning CSV values locally…";
        const worker = new Worker(new URL("../lib/csv-values.worker.js", import.meta.url), {type:"module"});
        catalogWorker = worker;
        function finish(data) {
            if (catalogWorker !== worker) return;
            catalog = data.values || {};
            catalogStatus = data.error ? "Value suggestions incomplete: " + data.error : "CSV value suggestions ready.";
            worker.terminate();
            catalogWorker = null;
        }
        worker.onmessage = event => finish(event.data);
        worker.onerror = () => finish({error:"Could not scan the file; enter values manually."});
        worker.postMessage(selected);
    }

    function importPlan() {
        if (columnDirty) throw new Error("Apply column mapping changes before importing.");
        if (!file || !rows.length) throw new Error("Choose a CSV file with data rows.");
        if (!sourceId || !chosen.length) throw new Error("Select at least one mapping for this source.");
        const dataset = datasetId.trim();
        if (!dataset || dataset.length > 100) throw new Error("Specify a stable dataset ID (1–100 characters).");
        return { dataset, items:chosen.map(item => { const normalized = normalizeMapping(item,targets,sourceId,columns,true); return normalized; }) };
    }

    async function validatePlan(plan) {
        validation = [];
        for (const item of plan.items) {
            notify("Validating " + item.name + "…");
            const payload = jsonRequest({ mapping:item, datasetId:plan.dataset, rows:$state.snapshot(rows) });
            if (new TextEncoder().encode(payload.body).length > 131_072) throw new Error("Sample exceeds the API preview limit (128 KiB).");
            try {
                const result = await request("/mappings/preview",payload);
                validation = [...validation,{ id:item.id, name:item.name, result }];
            } catch (error) {
                throw new Error(item.name + " (" + item.id + ") · Preview: " + error.message);
            }
        }
    }

    async function previewAll() {
        await action(async () => {
            results = [];
            await validatePlan(importPlan());
            notify("All selected mappings validated against the sample. No records saved.");
        });
    }

    async function save(item) {
        const existing = profiles.find(profile => profile.id === item.id);
        if (existing && signature(normalizeMapping(existing,targets,sourceId)) === signature(item)) {
            drafts = drafts.filter(profile => profile.id !== item.id);
            return;
        }
        const stored = await request(existing ? "/mappings/" + encodeURIComponent(item.id) : "/mappings", {
            ...jsonRequest(item), method:existing ? "PUT" : "POST"
        });
        profiles = [...profiles.filter(profile => profile.id !== item.id),stored];
        drafts = drafts.filter(profile => profile.id !== item.id);
    }

    async function saveDraft(item) {
        await action(async () => {
            const normalized = normalizeMapping(item,targets,sourceId,columns,!!file);
            if (file) await request("/mappings/preview",jsonRequest({mapping:normalized,datasetId:datasetId.trim(),rows:$state.snapshot(rows)}));
            await save(normalized);
            notify("Mapping saved. No CSV records imported.");
        });
    }

    async function importAll() {
        if (busy) return;
        importing = true;
        try {
            await action(async () => {
                const plan = importPlan();
                results = [];
                await validatePlan(plan);
                // Save and validate every profile before beginning the first upload.
                for (const item of plan.items) await save(item);
                for (const item of plan.items) {
                    notify("Importing " + item.name + "…");
                    const body = new FormData();
                    body.append("file",file);
                    try {
                        const result = await request("/mappings/" + encodeURIComponent(item.id) + "/import?datasetId=" + encodeURIComponent(plan.dataset),{method:"POST",body});
                        results = [...results,{id:item.id,name:item.name,result}];
                    } catch (error) {
                        results = [...results,{id:item.id,name:item.name,error:error.message}];
                        throw new Error(item.name + ": " + error.message + " Earlier batches may have committed. Later mappings were not started; replay with the same dataset ID.");
                    }
                }
                notify("Import completed for all selected mappings.");
            });
        } finally {
            importing = false;
        }
    }

    async function loadHistory(offset = 0) {
        await action(async () => {
            const data = await request("/sources/history?" + new URLSearchParams({sourceSystem:sourceId,offset,limit:51}));
            history = data.slice(0,50); historyOffset = offset; historyMore = data.length > 50;
            view = "history"; editorOpen = false;
        });
    }

    function invalidate() { validation = []; results = []; }
    onMount(() => { initialize(); return () => catalogWorker?.terminate(); });
</script>

<svelte:window ondragover={preventFileNavigation} ondrop={preventFileNavigation}/>

{#if toast}
    <div class="fixed bottom-12 right-3 z-[60] flex max-h-[60dvh] w-[min(440px,calc(100vw-24px))] items-start gap-3 overflow-auto rounded-md border bg-[var(--surface)] p-3 shadow-lg" style:border-color={toast.error ? "var(--danger)" : "var(--success)"} role={toast.error ? "alert" : "status"} aria-label="Import notification">
        <div class="min-w-0 flex-1"><strong style:color={toast.error ? "var(--danger)" : "var(--success)"}>{toast.error ? "Import error" : "Import completed"}</strong><p class="mt-1 break-words text-ink">{toast.error ? toast.text : "All selected mappings finished successfully."}</p></div>
        <button class="icon-button shrink-0" aria-label="Dismiss notification" onclick={() => toast = null}>×</button>
    </div>
{/if}

<div class="page-heading"><div><p class="eyebrow">DATA INTEGRATION</p><h1>Data import</h1><p>Choose a CSV file, identify its source and run the mapping profiles.</p></div><span class="status" role="status">{status}</span></div>
<div class="workspace-split import-workspace">
    <aside class="workspace-sidebar">
        <div class="flex items-center justify-between gap-2"><p class="sidebar-label">SOURCES</p><button class="secondary" disabled={busy} onclick={() => { addingSource = true; editorOpen = false; packageOpen = false; }}>+ Add</button></div>
        <label class="my-2">Filter sources<input type="search" bind:value={sourceFilter} placeholder="Filter sources…"></label>
        <nav aria-label="Import sources">
            {#each filteredSources as item (item.id)}
                <button class:active={item.id === sourceId} disabled={busy} onclick={() => selectSource(item.id)}><Icon name="database"/><span class="min-w-0 break-all">{item.name}</span></button>
            {:else}<p class="muted">No sources. Add one or load a source package.</p>{/each}
        </nav>
        <button class="secondary mt-3 w-full" disabled={busy || !targets.length} onclick={() => { packageOpen = true; addingSource = false; }}>Load mapping JSON</button>
        <button class="link mt-2 text-xs" disabled={busy || !targets.length} onclick={example}>Load example source package</button>
        {#if selectedSource}
            <div class="sidebar-divider"></div><p class="sidebar-label">{selectedSource.id}</p>
            <nav aria-label="Source workspace"><button class:active={view==="import"} disabled={busy} onclick={() => { view="import"; editorOpen=false; }}>Import plan</button><button class:active={view==="history"} disabled={busy} onclick={() => loadHistory()}>Import history</button></nav>
        {/if}
        {#if file}
                <div class="sidebar-divider"></div><p class="sidebar-label">CURRENT FILE</p><p class="sidebar-file">{fileName}</p><p class="muted">{catalogStatus}</p><p class="muted">{columns.length} columns · {(file.size/1_000_000).toFixed(2)} MB</p>
                <label class="mt-3">Filter columns<input type="search" bind:value={columnFilter}></label>
                <div class="column-list">{#each filteredColumns as column (column)}<div><span class="column-icon">#</span><span class="break-all">{column}</span></div>{/each}</div>
        {/if}
    </aside>
    <div class="workspace-content">
        {#if message}<p id="message" class:error={failed} class="mb-3" role={failed?"note":"status"}>{message}</p>{/if}
        {#if view === "import" && !editorOpen}
            <fieldset disabled={busy}>
                <section class="panel"><div class="section-heading"><span class="step">01</span><div><h2>Source file{selectedSource ? " · " + selectedSource.name : ""}</h2><p>Only a small sample is read locally before upload.</p></div></div>
                    <div class="dropzone" class:dragging={dragDepth > 0} role="region" aria-label="CSV file drop area" ondragenter={dragEnter} ondragover={dragOver} ondragleave={dragLeave} ondrop={dropFile}><strong>{dragDepth > 0 ? "Drop CSV here" : fileName || "Drag and drop a CSV file"}</strong><span>{fileInfo}</span><button type="button" class="secondary" disabled={busy} onclick={() => fileInput.click()}>{file?"Choose another file":"Choose file"}</button><input class="sr-only" type="file" id="file" aria-label="Choose CSV file" accept=".csv,text/csv" bind:this={fileInput} onchange={chooseFile}></div>
                    {#if file}<details open><summary>{columns.length} columns · {rows.length} sample rows · not uploaded</summary><DataTable {columns} {rows}/></details>{/if}
                    <label class="dataset mt-3">Dataset ID<input id="dataset" maxlength="100" bind:value={datasetId} oninput={invalidate} placeholder="Stable dataset identifier"><small>Keep this ID and row order unchanged when replaying the same dataset.</small></label>
                </section>
            </fieldset>
            <section class="panel">
                <div class="section-heading"><span class="step">02</span><div><h2>Data source</h2><p>Identify the system that provided this file. The file stays selected when you change the source.</p></div></div>
                <div class="grid grid-cols-[minmax(0,1fr)_auto_auto] items-end gap-2 max-[820px]:grid-cols-1">
                    {#if sources.length}
                    <label class="min-w-0">Source<Select label="Data source" bind:value={() => sourceId, selectSource} options={[{value:"",label:"Choose a source"},...sources.map(item=>({value:item.id,label:item.name}))]} disabled={busy}/></label>
                    {:else}
                        <p class="muted min-w-0">No sources registered yet. Create the first source or load a mapping JSON containing its source ID.</p>
                    {/if}
                    <button class="secondary" disabled={busy} onclick={() => { addingSource = true; packageOpen = false; }}>+ Add source</button>
                    <button class="secondary" disabled={busy || !targets.length} onclick={() => { packageOpen = true; addingSource = false; }}>Load profiles from JSON</button>
                </div>
            </section>
        {/if}
        {#if addingSource}
            <section class="panel"><h2>Add source</h2><p>Specify who provided the CSV, for example PIADE, MES or ERP. Reuse the same ID for later files from that system.</p><form class="fields-grid" onsubmit={registerSource}><label>Source ID<input required maxlength="100" bind:value={newSourceId} placeholder="PIADE"></label><label>Display name<input maxlength="200" bind:value={sourceName} placeholder="Optional, defaults to source ID"></label><div class="actions self-end"><button class="primary" disabled={busy}>Register source</button><button type="button" class="secondary" onclick={() => addingSource=false}>Cancel</button></div></form></section>
        {/if}
        {#if packageOpen}
            <section class="panel"><h2>Load mapping JSON</h2><p>Paste a mapping, an array of mappings, or a source package. The source namespace in JSON is used explicitly; no origin is inferred from CSV.</p><div class="actions"><button class="secondary" disabled={busy} onclick={() => jsonFile.click()}>Choose JSON file</button><a class="link self-center" href="/examples/piade-source.json" download>Download example package</a><input class="sr-only" type="file" accept=".json,application/json" aria-label="Choose mapping JSON file" bind:this={jsonFile} onchange={chooseJson}></div><label class="mt-3">Mapping or package JSON<textarea id="package-json" class="json-editor" rows="12" spellcheck="false" bind:value={packageText} disabled={busy}></textarea></label><div class="actions"><button class="primary" disabled={busy || !packageText.trim()} onclick={loadPackage}>Load profiles</button><button class="secondary" disabled={busy} onclick={() => packageOpen=false}>Cancel</button></div></section>
        {/if}
        {#if !selectedSource && file}
            {#key columnEditorVersion}
                <ColumnMapping {columns} {rows} {catalog} {targets} {sourceId} profiles={[...profiles,...drafts]} initial={columnInitial.filter((item,index,all) => all.findIndex(other => other.target === item.target) === index)} onaccept={acceptColumns} ondirty={value => columnDirty = value} disabled={busy}/>
            {/key}
        {/if}
        {#if !selectedSource}
            <p class="muted px-2">Select or register a source to add the mappings to the import plan.</p>
        {:else if view === "history"}
            <section class="panel"><div class="section-heading"><div><h2>Import history · {selectedSource.name}</h2><p>One entry per CSV profile execution. Failed attempts may have committed earlier batches.</p></div><button class="secondary ml-auto" disabled={busy} onclick={() => loadHistory(historyOffset)}>Refresh</button></div><div class="table-scroll"><table><thead><tr><th>Started (UTC)</th><th>File</th><th>Dataset</th><th>Profile</th><th>Status</th><th>Imported</th><th>Skipped</th><th>Error</th></tr></thead><tbody>{#each history as item (item.id)}<tr><td>{item.startedAt}</td><td>{item.fileName}</td><td>{item.datasetId}</td><td>{item.mappingId}</td><td>{item.status}</td><td>{item.importedCount ?? "—"}</td><td>{item.skippedCount ?? "—"}</td><td title={item.error || ""}>{item.error || "—"}</td></tr>{:else}<tr><td colspan="8">No recorded executions yet.</td></tr>{/each}</tbody></table></div><div class="actions"><button class="secondary" disabled={busy || !historyOffset} onclick={() => loadHistory(Math.max(0,historyOffset-50))}>Previous</button><button class="secondary" disabled={busy || !historyMore} onclick={() => loadHistory(historyOffset+50)}>Next</button></div></section>
        {:else if editorOpen}
            <MappingEditor initial={editing} {sourceId} {targets} {columns} {rows} {catalog} hasFile={!!file} onaccept={acceptMapping} oncancel={() => editorOpen=false}/>
        {:else}
            <fieldset disabled={busy}>
                <section class="panel"><div class="section-heading"><span class="step">03</span><div><h2>Mapping profiles</h2><p>Choose what to extract from the CSV. Each mapping links source columns to one destination model (for example Equipment or Downtime).</p></div><button class="secondary ml-auto" onclick={() => { if (file) { if (canReplaceColumns()) { queue = []; restoreColumnEditor(); } } else openEditor(); }}>+ New mapping</button><button class="secondary" onclick={() => packageOpen=true}>Load mapping JSON</button></div>
                    <div class="table-scroll"><table><thead><tr><th>Use</th><th>Profile</th><th>Target</th><th>Status</th><th>Actions</th></tr></thead><tbody>{#each available as item (item.id)}
                        {@const saved = profiles.some(profile => profile.id === item.id) && !drafts.some(profile => profile.id === item.id)}
                        <tr><td><input type="checkbox" data-profile-id={item.id} aria-label={"Use " + item.name} checked={queue.includes(item.id)} disabled={!!file && !compatibleMapping(item,targets,columns)} onchange={event => toggle(item.id,event.currentTarget.checked)}></td><td>{item.name}<small class="block">{item.id}</small></td><td>{item.target}</td><td>{saved?"Saved":profiles.some(profile => profile.id === item.id)?"Modified":"Draft"}{#if file && !compatibleMapping(item,targets,columns)}<small class="block text-muted">Incompatible CSV or rules</small>{/if}</td><td><div class="flex gap-2"><button class="link" onclick={() => { if (file) toggle(item.id,true); else openEditor(item,saved); }}>Edit</button><button class="link" onclick={() => exportMapping(item)}>Export JSON</button>{#if !saved}<button class="link" disabled={columnDirty} onclick={() => saveDraft(item)}>Save</button><button class="link" onclick={() => removeDraft(item.id)}>Remove</button>{/if}</div></td></tr>
                    {:else}<tr><td colspan="5" class="muted">No profiles for this source. Create one or load JSON.</td></tr>{/each}</tbody></table></div>
                </section>
                {#if file}
            {#key columnEditorVersion}
                <ColumnMapping {columns} {rows} {catalog} {targets} {sourceId} profiles={[...profiles,...drafts]} initial={columnInitial.filter((item,index,all) => all.findIndex(other => other.target === item.target) === index)} onaccept={acceptColumns} ondirty={value => columnDirty = value} disabled={busy}/>
            {/key}
        {/if}
                <section id="import-plan" class="panel"><div class="section-heading"><span class="step">04</span><div><h2>Import plan</h2><p>Mappings run in the displayed order. Put referenced objects before dependent records (for example Equipment before Downtime).</p></div></div>
                    {#each chosen as item,index (item.id)}<div class="plan-row"><span class="step">{index+1}</span><span class="min-w-0 flex-1 break-words">{item.name} · {item.target}</span><button class="secondary" aria-label={"Move " + item.name + " up"} disabled={index===0} onclick={() => move(index,-1)}>↑</button><button class="secondary" aria-label={"Move " + item.name + " down"} disabled={index===chosen.length-1} onclick={() => move(index,1)}>↓</button></div>{:else}<p class="muted">Select mapping profiles above.</p>{/each}
                    <div class="actions"><button id="preview" class="secondary" disabled={!file || !chosen.length || columnDirty} onclick={previewAll}>Validate all</button><button id="import" class="primary inline-flex min-w-[7rem] items-center justify-center gap-2" disabled={busy || !file || !chosen.length || columnDirty} aria-busy={importing} onclick={importAll}>{#if importing}<span aria-hidden="true" class="size-3.5 shrink-0 rounded-full border-2 border-current border-r-transparent motion-safe:animate-spin"></span>Importing…{:else}Import all{/if}</button></div>
                    <p class="footnote">Import validates the sample, saves draft profiles, then uploads the file once per selected profile. Each server batch commits independently. A failure stops later profiles.</p>
                </section>
                {#each validation as item (item.id)}<section class="panel"><h2>Preview · {item.name}</h2><p>{item.result.rowsScanned} sample rows · {item.result.filteredRows} filtered · {item.result.records.length} converted</p>{#if item.result.records.length}<details><summary>Converted records</summary><DataTable columns={[...new Set(item.result.records.flatMap(record => Object.keys(record.data)))]} rows={item.result.records.map(record => record.data)}/></details>{/if}</section>{/each}
                {#if results.length}<section class="panel"><div class="section-heading"><div><h2>Import results</h2></div>{#if !busy && !results.some(item => item.error)}<button class="secondary" onclick={() => onnavigate("overview")}>View warehouse</button><button class="secondary" onclick={() => onnavigate("explorer",sourceId)}>Browse records</button><button class="primary" onclick={() => onnavigate("analytics",sourceId)}>Open analytics</button>{/if}</div><div class="table-scroll"><table><thead><tr><th>Profile</th><th>Scanned</th><th>Filtered</th><th>Imported</th><th>Skipped</th><th>Status</th></tr></thead><tbody>{#each results as item (item.id)}<tr><td>{item.name}</td><td>{item.result?.rowsScanned ?? "—"}</td><td>{item.result?.filteredRows ?? "—"}</td><td>{item.result?.importedCount ?? "—"}</td><td>{item.result?.skippedCount ?? "—"}</td><td>{item.error || "Completed"}</td></tr>{/each}</tbody></table></div></section>{/if}
            </fieldset>
        {/if}
    </div>
</div>
