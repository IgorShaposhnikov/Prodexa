<script>
    import { onMount } from "svelte";
    import { readResponse } from "../lib/api.js";
    import { readCsvSample } from "../lib/csv-sample.mjs";
    import { buildMapping, fieldState, signature, supportsReference } from "../lib/mapping.mjs";
    import DataTable from "./DataTable.svelte";
    import { matchesPiade, piadeEquipment, piadeDowntime } from "../lib/piade.mjs";

    const blankProfile = () => ({ id: "", name: "", sourceSystem: "", target: "", sourceRevision: "1", sourceRecordIdColumn: "" });
    let targets = $state([]);
    let profiles = $state([]);
    let profile = $state(blankProfile());
    let selectedProfile = $state("");
    let bindings = $state({});
    let filters = $state([]);
    let columns = $state([]);
    let rows = $state([]);
    let file = $state(null);
    let fileInput;
    let dragDepth = $state(0);
    let columnFilter = $state("");
    let filteredColumns = $derived(columns.filter(column => column.toLowerCase().includes(columnFilter.toLowerCase())));
    let fileName = $state("");
    let fileInfo = $state("UTF-8, comma separated · up to 75 MB");
    let datasetId = $state("");
    let saved = $state(null);
    let busy = $state(false);
    let status = $state("Connecting…");
    let message = $state("");
    let failed = $state(false);
    let preview = $state(null);
    let imported = $state(null);

    let fields = $derived(targets.find(item => item.target === profile.target)?.fields || []);
    let mapping = $derived(buildMapping(profile, fields, bindings, filters, columns, !!file));
    let mappingSignature = $derived(signature(mapping));
    let unchanged = $derived(!!saved && saved.signature === mappingSignature);
    let visiblePreview = $derived(preview && preview.signature === mappingSignature && preview.datasetId === datasetId && preview.file === file ? preview.result : null);
    let visibleImport = $derived(imported && imported.signature === mappingSignature && imported.datasetId === datasetId && imported.file === file ? imported.result : null);
    let convertedRows = $derived(visiblePreview?.records.map(record => record.data) || []);
    let convertedColumns = $derived([...new Set(convertedRows.flatMap(row => Object.keys(row)))]);

    function notify(text, error = false) {
        message = text;
        failed = error;
    }

    async function request(path, init = {}) {
        const response = await fetch("/api/import" + path, init);
        return readResponse(response);
    }

    function jsonRequest(body) {
        return { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) };
    }

    function resetResults() {
        preview = null;
        imported = null;
    }

    function loadProfile(item, registered = true) {
        profile = { ...blankProfile(), ...(item ? {
            id: item.id, name: item.name, sourceSystem: item.sourceSystem, target: item.target,
            sourceRevision: item.sourceRevision || "1", sourceRecordIdColumn: item.sourceRecordIdColumn || ""
        } : {}) };
        selectedProfile = registered ? item?.id || "" : "";
        const targetFields = targets.find(target => target.target === profile.target)?.fields || [];
        bindings = Object.fromEntries(targetFields.map(field => [field.name, fieldState(field, item?.fields?.[field.name])]));
        filters = Object.entries(item?.filters || {}).map(([column, values]) => ({ column, values: values.join("\n") }));
        saved = item && registered ? { id: item.id, signature: signature(buildMapping(profile, targetFields, bindings, filters, columns, !!file)) } : null;
        resetResults();
    }

    function loadPreset(preset) {
        const existing = profiles.find(item => item.id === preset.id);
        loadProfile(preset, false);

        if (existing) {
            const expected = signature(buildMapping(profile, targets.find(item => item.target === preset.target)?.fields || [], bindings, filters, columns, !!file));
            loadProfile(existing);

            if (saved.signature !== expected) {
                loadProfile(preset, false);
                notify("A different saved profile has this ID. Load the existing profile or choose a new ID before saving.", true);
                return;
            }
        }

        notify(existing ? "Saved PIADE profile loaded." : "PIADE mapping prepared. Preview and save it before importing.");
    }

    function changeTarget(event) {
        profile.target = event.currentTarget.value;
        const targetFields = targets.find(target => target.target === profile.target)?.fields || [];
        bindings = Object.fromEntries(targetFields.map(field => [field.name, fieldState(field)]));
        resetResults();
    }

    function columnOptions(selected) {
        return [...columns, ...(selected && !columns.includes(selected) ? [selected] : [])];
    }

    async function action(callback) {
        if (busy) return;
        busy = true;
        try { await callback(); }
        catch (error) { notify(error.message || String(error), true); }
        finally { busy = false; }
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
        if (!selected || busy) return;
        if (!/\.csv$/i.test(selected.name)) {
            notify("Choose a CSV file (.csv).", true);
            return;
        }
        if (!selected.size || selected.size > 75_000_000) {
            notify("Choose a nonempty CSV no larger than 75 MB.", true);
            return;
        }

        await action(async () => {
            file = null;
            columns = [];
            rows = [];
            resetResults();
            fileName = selected?.name || "";
            fileInfo = selected ? (selected.size / 1_000_000).toFixed(2) + " MB · local file" : "UTF-8, comma separated · up to 75 MB";
            const sample = await readCsvSample(selected);
            file = selected;
            columns = sample.columns;
            rows = sample.rows;
            columnFilter = "";
            if (!datasetId) datasetId = selected.name.replace(/\.csv$/i, "").slice(0, 100);
            notify("CSV header and sample read locally.");
        });
    }

    function validatedMapping() {
        return buildMapping(profile, fields, bindings, filters, columns, !!file, true);
    }

    function dataset() {
        const id = datasetId.trim();
        if (!id) throw new Error("Enter a stable dataset ID.");
        return id;
    }

    async function previewMapping() {
        await action(async () => {
            resetResults();
            const current = validatedMapping();
            const payload = jsonRequest({ mapping: current, datasetId: dataset(), rows: $state.snapshot(rows) });
            if (new TextEncoder().encode(payload.body).length > 131_072) throw new Error("The first 20 rows exceed the API preview limit (128 KiB).");
            notify("Validating sample with the backend…");
            const result = await request("/mappings/preview", payload);
            preview = { signature: signature(current), datasetId, file, result };
            notify("Preview complete. No data or profile was saved.");
        });
    }

    async function saveProfile() {
        await action(async () => {
            const current = validatedMapping();
            if (profiles.some(item => item.id === current.id)) throw new Error("This profile ID already exists. Load it or choose a new ID for an edited profile.");
            const item = await request("/mappings", jsonRequest(current));
            profiles = [...profiles, item];
            loadProfile(item);
            notify("Profile saved. No CSV records have been imported.");
        });
    }

    async function importFile() {
        await action(async () => {
            const current = validatedMapping();
            const id = dataset();
            if (!saved || signature(current) !== saved.signature) throw new Error("Save the mapping first.");
            if (!file) throw new Error("Choose a CSV file.");
            resetResults();
            const body = new FormData();
            body.append("file", file);
            notify("Importing full CSV. Keep this page open until the server responds.");
            const result = await request("/mappings/" + encodeURIComponent(saved.id) + "/import?datasetId=" + encodeURIComponent(id), { method: "POST", body });
            imported = { signature: signature(current), datasetId, file, result };
            notify("Import completed.");
        });
    }

    async function initialize() {
        await action(async () => {
            [targets, profiles] = await Promise.all([request("/targets"), request("/mappings")]);
            status = "API connected";
        });
        if (!targets.length) status = "API unavailable";
    }

    onMount(() => { initialize(); });
</script>

<svelte:window ondragover={preventFileNavigation} ondrop={preventFileNavigation}/>

<div class="page-heading">
    <div><p class="eyebrow">DATA INTEGRATION</p><h1>CSV import</h1><p>Connect a source file to your manufacturing data model.</p></div>
    <span class:error={!targets.length && status === "API unavailable"} class="status" role="status">{status}</span>
</div>
<div class="workspace-split import-workspace">
    <aside class="workspace-sidebar">
        <p class="sidebar-label">SOURCE FILE</p>
        <p class="sidebar-file">{fileName || "No file selected"}</p>
        {#if file}
            <dl class="source-properties mt-3"><dt>Size</dt><dd>{(file.size / 1_000_000).toFixed(2)} MB</dd><dt>Columns</dt><dd>{columns.length}</dd><dt>Preview rows</dt><dd>{rows.length}</dd><dt>Format</dt><dd>{matchesPiade(columns) ? "PIADE-compatible" : "CSV"}</dd></dl>
            <div class="sidebar-divider"></div>
            <label class="mb-2">Source columns<input type="search" bind:value={columnFilter} placeholder="Filter columns…"></label>
            <div class="column-list">{#each filteredColumns as column (column)}<div><span class="column-icon">#</span><span class="break-all">{column}</span></div>{:else}<p class="muted">No matching columns.</p>{/each}</div>
        {:else}<p class="muted mt-2">Choose or drop a file to inspect its structure.</p>{/if}
        <div class="sidebar-divider"></div>
        <p class="sidebar-label">CURRENT MAPPING</p>
        <dl class="source-properties"><dt>Profile</dt><dd>{profile.id || "New profile"}</dd><dt>Target</dt><dd>{profile.target || "Not selected"}</dd><dt>Mapped fields</dt><dd>{Object.keys(mapping.fields).length} / {fields.length}</dd><dt>Dataset</dt><dd>{datasetId || "—"}</dd></dl>
    </aside>
    <fieldset disabled={busy} class="workspace-content">
    <section class="panel" id="source-file">
        <div class="section-heading"><span class="step">01</span><div><h2>Source file</h2><p>Read columns and sample rows in your browser. The file stays local until import.</p></div></div>
        <div class="dropzone" class:dragging={dragDepth > 0} role="region" aria-label="CSV file drop area" ondragenter={dragEnter} ondragover={dragOver} ondragleave={dragLeave} ondrop={dropFile}>
            <strong>{dragDepth > 0 ? "Drop CSV here" : fileName || "Drag and drop a CSV file"}</strong>
            <span>{fileInfo}</span>
            <button type="button" class="secondary" onclick={() => fileInput.click()} disabled={busy}>{file ? "Choose another file" : "Choose file"}</button>
            <input class="sr-only" type="file" id="file" aria-label="Choose CSV file" accept=".csv,text/csv" bind:this={fileInput} onchange={chooseFile}>
        </div>
        {#if failed && message}<p class="error mt-2" role="alert">{message}</p>{/if}
        {#if file}<div id="source-summary" class="muted">{columns.length} columns · {rows.length} sample rows · not uploaded</div><DataTable {columns} {rows}/>{/if}
    </section>
    <section class="panel" id="mapping-profile">
        <div class="section-heading"><span class="step">02</span><div><h2>Mapping profile</h2><p>Choose a saved profile or configure a new one. Each profile maps one target model.</p></div></div>
        {#if file && matchesPiade(columns)}
            <div class="notice preset-box">
                <div><strong>PIADE-compatible CSV</strong><p>Import equipment first, then downtime using the same file. Keep the original dataset ID for a replay.</p></div>
                <div class="flex flex-wrap gap-2"><button type="button" class="secondary" disabled={!targets.length} onclick={() => loadPreset(piadeEquipment)}>1. Equipment</button><button type="button" class="secondary" disabled={!targets.length} onclick={() => loadPreset(piadeDowntime)}>2. Downtime</button></div>
            </div>
        {/if}
        <div class="profile-toolbar">
            <label>Saved profiles<select id="profiles" value={selectedProfile} onchange={event => { loadProfile(profiles.find(item => item.id === event.currentTarget.value)); notify(saved ? "Saved profile loaded. To change it, use a new profile ID." : "New profile."); }}><option value="">New profile</option>{#each profiles as item (item.id)}<option value={item.id}>{item.name} · {item.target}</option>{/each}</select></label>
            <button class="secondary" type="button" onclick={() => { loadProfile(null); notify("New profile."); }}>New profile</button>
        </div>
        <div class="fields-grid">
            <label>Profile ID<input id="profile-id" maxlength="100" bind:value={profile.id} placeholder="piade-downtime-v1"></label>
            <label>Profile name<input id="profile-name" maxlength="200" bind:value={profile.name} placeholder="PIADE Downtime"></label>
            <label>Source system<input id="source-system" maxlength="100" bind:value={profile.sourceSystem} placeholder="PIADE"></label>
            <label>Target model<select id="target" value={profile.target} onchange={changeTarget}><option value="">Choose a model</option>{#each targets as item (item.target)}<option value={item.target}>{item.target}</option>{/each}</select></label>
            <label>Source revision<input id="revision" maxlength="100" bind:value={profile.sourceRevision}></label>
            <label>Source record ID column<select id="source-id" bind:value={profile.sourceRecordIdColumn}><option value="">Generated from dataset and row</option>{#each columnOptions(profile.sourceRecordIdColumn) as column}<option value={column}>{column}{columns.includes(column) ? "" : " (not in current file)"}</option>{/each}</select></label>
        </div>
        {#if profile.target === "Downtime"}<div class="notice">Downtime references existing equipment. Import the Equipment target first if the machines are not yet in Prodexa.</div>{/if}
        <div class="bindings">
            {#if fields.length}
                <div class="binding-header"><span>Target field</span><span>Mapping type</span><span>Source value</span><span>Conversion</span></div>
                {#each fields as field (field.name)}
                    {@const row = bindings[field.name]}
                    {#if row}
                        <div class="binding" data-field={field.name}>
                            <div><strong class="field-name">{field.name}</strong><span class="field-type" class:required={field.required}>{field.convertTo} · {field.required ? "required" : "optional"}</span>{#if field.values?.length}<span class="field-type">{field.values.join(" / ")}</span>{/if}</div>
                            <label>Source<select class="mode" bind:value={row.mode}><option value="">Not mapped</option><option value="column">CSV column</option><option value="constant">Constant</option>{#if field.name === "id" && field.convertTo === "string"}<option value="generate">Generated ID</option>{/if}</select></label>
                            <div class="rule">
                                {#if row.mode === "column"}
                                    <label>CSV column<select class="source-column" bind:value={row.column}><option value="">Choose a column</option>{#each columnOptions(row.column) as column}<option value={column}>{column}{columns.includes(column) ? "" : " (not in current file)"}</option>{/each}</select></label>
                                {:else if row.mode === "constant"}
                                    {#if field.values?.length || field.convertTo === "boolean"}
                                        <label>Constant<select class="constant" bind:value={row.constant}><option value="">Choose value</option>{#each field.values || ["true", "false"] as value}<option value={value}>{value}</option>{/each}</select></label>
                                    {:else}<label>Constant<input class="constant" bind:value={row.constant} placeholder="Literal value"></label>{/if}
                                {:else if row.mode === "generate"}<p class="muted">Stable ID from profile, dataset and source row.</p>{/if}
                            </div>
                            <div class="rule">
                                {#if field.convertTo === "datetime_utc" && ["column", "constant"].includes(row.mode)}
                                    <label>Source date format<select bind:value={row.sourceFormat}><option value="iso8601">Date with UTC offset</option><option value="utc_naive">Date without offset (UTC)</option><option value="unix_seconds">Unix seconds</option><option value="unix_milliseconds">Unix milliseconds</option></select></label>
                                {/if}
                                {#if field.convertTo === "boolean" && row.mode === "column"}<label>True when equal to (optional)<input bind:value={row.equals} placeholder="e.g. scheduled_downtime"></label>{/if}
                                {#if supportsReference(profile.target, field.name) && ["column", "constant"].includes(row.mode)}<label>External source namespace (optional)<input bind:value={row.referenceSourceSystem} maxlength="100" placeholder="Empty = canonical ID"></label>{/if}
                            </div>
                        </div>
                    {/if}
                {/each}
            {:else}<p class="muted">Choose a target model to configure its fields.</p>{/if}
        </div>
        <div class="subheading"><div><h3>Row filters</h3><p>All configured filters must match. Enter allowed values on separate lines.</p></div><button class="secondary" type="button" onclick={() => { filters = [...filters, { column: "", values: "" }]; }}>Add filter</button></div>
        {#each filters as filter, index}
            <div class="filter-row"><label>CSV column<select bind:value={filter.column}><option value="">Choose a column</option>{#each columnOptions(filter.column) as column}<option value={column}>{column}</option>{/each}</select></label><label>Allowed values<textarea rows="2" bind:value={filter.values}></textarea></label><button class="danger" type="button" onclick={() => { filters = filters.filter((_, position) => position !== index); }}>Remove</button></div>
        {/each}
        <details><summary>Mapping JSON</summary><pre>{JSON.stringify(mapping, null, 2)}</pre></details>
    </section>
    <section class="panel" id="validate-import">
        <div class="section-heading"><span class="step">03</span><div><h2>Validate and import</h2><p>Preview uses up to 20 client-parsed rows. Import sends the full CSV to the API.</p></div></div>
        <label class="dataset">Dataset ID<input id="dataset" maxlength="100" bind:value={datasetId} placeholder="piade-2020-2021"><small>Keep the same ID and row order when replaying the same dataset.</small></label>
        <div class="actions"><button id="preview" class="secondary" disabled={!file || !rows.length || !targets.length} onclick={previewMapping}>Preview mapping</button><button id="save" class="secondary" disabled={!targets.length || unchanged} onclick={saveProfile}>Save profile</button><button id="import" class="primary" disabled={!file || !unchanged} onclick={importFile}>Import CSV</button></div>
        <p id="message" role="status" aria-live="polite" class:error={failed}>{message}</p>
        {#if visiblePreview}
            <h3>Converted preview</h3>
            <div class="metrics">{#each [["rowsScanned", "Sample rows"], ["filteredRows", "Filtered"]] as [key, title]}<div class="metric"><span>{title}</span><strong>{Number(visiblePreview[key]).toLocaleString()}</strong></div>{/each}</div>
            {#if visiblePreview.records.some(record => Object.keys(record.objectReferences || {}).length)}<p class="muted">External identifiers are shown before lookup. Registered aliases are resolved during import.</p>{/if}
            {#if convertedRows.length}<DataTable columns={convertedColumns} rows={convertedRows}/>{:else}<p>No sample rows matched the filters.</p>{/if}
        {/if}
        {#if visibleImport}
            <h3>Import result</h3>
            <div class="metrics">{#each [["rowsScanned", "Rows scanned"], ["filteredRows", "Filtered"], ["importedCount", "Imported"], ["skippedCount", "Unchanged / skipped"]] as [key, title]}<div class="metric"><span>{title}</span><strong>{Number(visibleImport[key]).toLocaleString()}</strong></div>{/each}</div>
        {/if}
        <p class="footnote">Each import batch commits independently. Correct errors and replay the same dataset to skip unchanged records.</p>
    </section>
    </fieldset>
</div>
