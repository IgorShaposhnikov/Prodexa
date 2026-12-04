<script>
    import { Tabs } from "bits-ui";
    import { untrack } from "svelte";
    import Select from "./Select.svelte";
    import CsvValueSelect from "./CsvValueSelect.svelte";
    import { buildMapping, fieldState, editorState, parseMappingJson, supportsReference } from "../lib/mapping.mjs";

    let { initial, sourceId, targets, columns, rows, catalog, hasFile, onaccept, oncancel } = $props();
    const blank = () => ({ id: "", name: "", sourceSystem: sourceId, target: "", sourceRevision: "1", sourceRecordIdColumn: "" });
    const initialMapping = untrack(() => initial ? editorState(initial, targets, sourceId) : null);
    let profile = $state(initialMapping?.profile || untrack(blank));
    let bindings = $state(initialMapping?.bindings || {});
    let filters = $state(initialMapping?.filters || []);
    let fields = $derived(targets.find(item => item.target === profile.target)?.fields || []);
    let mapping = $derived(buildMapping(profile, fields, bindings, filters, columns, hasFile));
    let mode = $state("visual");
    let json = $state("");
    let error = $state("");

    function sampleValue(column) {
        return rows.find(row => row[column] != null && row[column] !== "")?.[column] ?? "—";
    }

    function columnsFor(selected, placeholder = "Choose a column") {
        return [{ value: "", label: placeholder }, ...[...columns, ...(selected && !columns.includes(selected) ? [selected] : [])].map(value => ({ value, label: value + (columns.includes(value) ? "" : " (not in current file)") }))];
    }

    function changeTarget(value) {
        profile.target = value;
        bindings = Object.fromEntries((targets.find(item => item.target === value)?.fields || []).map(field => [field.name, fieldState(field)]));
    }

    function applyJson() {
        const item = parseMappingJson(json);
        const next = editorState(item, targets, sourceId);
        profile = next.profile;
        bindings = next.bindings;
        filters = next.filters;
        return next;
    }

    function switchMode(value) {
        try {
            if (value === "json") json = JSON.stringify(mapping, null, 2);
            else applyJson();
            mode = value;
            error = "";
        } catch (reason) { error = reason.message; }
    }

    function accept() {
        try {
            const next = mode === "json" ? applyJson() : { profile, fields, bindings, filters };
            onaccept(buildMapping(next.profile, next.fields, next.bindings, next.filters, columns, hasFile, true));
        } catch (reason) { error = reason.message; }
    }
</script>

<section class="panel">
    <div class="section-heading"><div><h2>Mapping editor</h2><p>Source: {sourceId}. One profile describes one destination model. Saved profiles are immutable.</p></div><button class="secondary ml-auto" onclick={oncancel}>Back to import</button></div>
    <Tabs.Root value={mode} onValueChange={switchMode}>
        <Tabs.List class="mb-3 flex gap-1 border-b border-line pb-2" aria-label="Mapping editor mode"><Tabs.Trigger class="tab" value="visual">Visual editor</Tabs.Trigger><Tabs.Trigger class="tab" value="json">JSON editor</Tabs.Trigger></Tabs.List>
        <Tabs.Content value="visual">
            <div class="fields-grid">
                <label>Profile ID<input id="profile-id" maxlength="100" bind:value={profile.id} placeholder="equipment-v1"></label>
                <label>Profile name<input id="profile-name" maxlength="200" bind:value={profile.name} placeholder="Equipment"></label>
                <label>Source revision<input id="revision" maxlength="100" bind:value={profile.sourceRevision}></label>
                <label>Target model<Select id="target" label="Target model" bind:value={() => profile.target, changeTarget} options={[{value:"",label:"Choose a model"}, ...targets.map(item => ({value:item.target,label:item.target}))]}/></label>
                <label>Source record ID column<Select id="source-id" label="Source record ID column" bind:value={profile.sourceRecordIdColumn} options={columnsFor(profile.sourceRecordIdColumn,"Generated from dataset and row")}/></label>
            </div>
            <div class="bindings">
                {#if fields.length}
                    <div class="binding-header"><span>Destination field</span><span>Value source</span><span>CSV column / value</span><span>Conversion</span></div>
                    {#each fields as field (field.name)}
                        {@const row = bindings[field.name]}
                        {#if row}
                            <div class="binding" data-field={field.name}>
                                <div><strong class="field-name">{field.name}</strong><span class="field-type" class:required={field.required}>{field.convertTo} · {field.required ? "required" : "optional"}</span></div>
                                <label>Source<Select label={field.name + " mapping type"} bind:value={row.mode} options={[{value:"",label:"Not mapped"},{value:"column",label:"CSV column"},{value:"constant",label:"Constant"},...(field.convertTo === "string" ? [{value:"generate",label:"Generated ID"}] : [])]}/></label>
                                <div class="rule">
                                    {#if row.mode === "column"}<label>CSV column<Select label={field.name + " CSV column"} bind:value={row.column} options={columnsFor(row.column)}/></label>
                                        {#if row.column && hasFile}<p class="muted break-all">Example: <code>{sampleValue(row.column)}</code></p>{/if}
                                    {:else if row.mode === "constant"}
                                        {#if field.values?.length || field.convertTo === "boolean"}<label>Constant<Select label={field.name + " constant"} bind:value={row.constant} options={[{value:"",label:"Choose value"},...(field.values || ["true","false"]).map(value => ({value,label:value}))]}/></label>
                                        {:else}<label>Constant<input bind:value={row.constant} placeholder="Literal value"></label>{/if}
                                    {:else if row.mode === "generate"}<p class="muted">Stable ID from profile, dataset and source row.</p>{/if}
                                </div>
                                <div class="rule">
                                    {#if field.convertTo === "datetime_utc" && ["column","constant"].includes(row.mode)}<label>Source date format<Select label={field.name + " timestamp format"} bind:value={row.sourceFormat} options={[{value:"iso8601",label:"Date with UTC offset"},{value:"utc_naive",label:"Date without offset (UTC)"},{value:"unix_seconds",label:"Unix seconds"},{value:"unix_milliseconds",label:"Unix milliseconds"}]}/></label>{/if}
                                    {#if field.convertTo === "boolean" && row.mode === "column"}<label class="check-label"><input type="checkbox" bind:checked={row.equalsEnabled}> Compare to value</label>{#if row.equalsEnabled}<label>True when equal to<CsvValueSelect bind:value={row.equals} {rows} {catalog} column={row.column} label="True when equal to"/></label>{/if}{/if}
                                    {#if supportsReference(profile.target, field.name) && ["column","constant"].includes(row.mode)}<label>External source namespace<input bind:value={row.referenceSourceSystem} maxlength="100" placeholder="Empty = canonical ID"></label>{/if}
                                </div>
                            </div>
                        {/if}
                    {/each}
                {:else}<p class="muted">Choose a destination model above. Its fields will appear here; for each field, choose a CSV column, constant or generated ID. Unused CSV columns do not need a mapping.</p>{/if}
            </div>
            <div class="subheading"><div><h3>Row filters</h3><p>All filters must match. Select or type allowed values in each filter.</p></div><button class="secondary" onclick={() => filters = [...filters,{column:"",values:""}]}>Add filter</button></div>
            {#each filters as filter, index (filter)}
                <div class="grid grid-cols-[minmax(0,1fr)_minmax(0,2fr)_5rem] items-start gap-2.5 mb-2 max-[820px]:grid-cols-1"><label>CSV column<Select label={"Filter " + (index+1) + " column"} bind:value={filter.column} onchange={() => { filter.values = ""; filter.originalValues = []; filter.initialText = ""; }} options={columnsFor(filter.column)}/></label><label>Allowed values<CsvValueSelect value={filter.originalValues ?? (filter.values ? filter.values.split(/\r?\n/) : [])} {rows} {catalog} column={filter.column} label={"Filter " + (index+1) + " allowed values"} multiple disabled={!filter.column} onvalueschange={values => { filter.originalValues = values; filter.initialText = values.join("\n"); filter.values = filter.initialText; }}/></label><button class="danger mt-[1.25rem] h-8" onclick={() => filters = filters.filter((_, i) => i !== index)}>Remove</button></div>
            {/each}
        </Tabs.Content>
        <Tabs.Content value="json">
            <label>Mapping JSON<textarea id="mapping-json" class="json-editor" rows="20" spellcheck="false" bind:value={json}></textarea></label>
            <p class="footnote">Paste one mapping object. Use JSON strings for precise numeric constants. Source must match {sourceId}.</p>
        </Tabs.Content>
    </Tabs.Root>
    {#if error}<p class="error mt-3" role="alert">{error}</p>{/if}
    <div class="actions"><button class="primary" onclick={accept}>Use mapping</button><button class="secondary" onclick={oncancel}>Cancel</button></div>
</section>
