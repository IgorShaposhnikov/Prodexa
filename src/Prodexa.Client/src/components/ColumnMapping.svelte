<script>
    import Select from "./Select.svelte";
    import CsvValueSelect from "./CsvValueSelect.svelte";
    import { compileColumns, automaticId, restoreColumns } from "../lib/column-mapping.mjs";
    import { supportsReference } from "../lib/mapping.mjs";
    import { untrack } from "svelte";

    let { columns, rows, catalog, targets, sourceId, profiles, initial = [], onaccept, ondirty, disabled = false } = $props();
    const restored = untrack(() => restoreColumns(initial, targets, columns, sourceId));
    let nextId = restored.nextId;
    function assignment(column, mode = "column") {
        return { key: nextId++, column, mode, target: "", field: "", constant: "", sourceFormat: "iso8601", equalsEnabled: false, equals: "", referenceSourceSystem: "" };
    }
    let assignments = $state(restored.assignments);
    let groups = $state(restored.groups);
    let baseline = $state(JSON.stringify([restored.assignments,restored.groups]));
    let dirty = $derived(JSON.stringify([assignments,groups]) !== baseline);
    $effect(() => { ondirty?.(dirty); });
    let expanded = $state(true);
    let error = $state("");
    let applied = $state(untrack(() => initial.map(item => item.id)));
    let appliedSource = $state(untrack(() => sourceId));
    let appliedHere = $derived(appliedSource === sourceId ? applied : []);
    let activeTargets = $derived([...new Set(assignments.filter(item => item.target).map(item => item.target))]);
    let targetOptions = $derived([{ value:"",label:"Not mapped" }, ...targets.map(item => ({value:item.target,label:item.target}))]);
    const formats = [{value:"iso8601",label:"Date with UTC offset"},{value:"utc_naive",label:"Date without offset (UTC)"},{value:"unix_seconds",label:"Unix seconds"},{value:"unix_milliseconds",label:"Unix milliseconds"}];

    function sample(column) {
        return rows.find(row => row[column] != null && row[column] !== "")?.[column] ?? "—";
    }

    function definition(row) {
        return targets.find(item => item.target === row.target)?.fields.find(item => item.name === row.field);
    }

    function destinationFields(row) {
        return (targets.find(item => item.target === row.target)?.fields || []).map(field => {
            const assigned = assignments.find(other => other.key !== row.key && other.target === row.target && other.field === field.name);
            const disabled = Boolean(assigned) || (row.mode === "generate" && field.convertTo !== "string");
            const suffix = assigned ? " (assigned to " + (assigned.column || assigned.mode) + ")" : "";
            return {value:field.name,label:field.name + (field.required?" *":"") + suffix,disabled};
        });
    }

    function chooseTarget(key, value) {
        const row = assignments.find(item => item.key === key);
        if (!row || row.target === value) return;
        row.target = value;
        row.field = "";
        if (value && !groups[value]) {
            groups[value] = { id: "", name: value, sourceRevision: "1", sourceRecordIdColumn: "", filters: [] };
        }
        error = "";
    }

    function chooseField(key, value) {
        const row = assignments.find(item => item.key === key);
        if (!row || row.field === value) return;
        row.field = value;
        row.constant = ""; row.sourceFormat = "iso8601"; row.equalsEnabled = false; row.equals = ""; row.referenceSourceSystem = "";
        error = "";
    }

    function duplicate(row) {
        const index = assignments.findIndex(item => item.key === row.key);
        assignments.splice(index + 1, 0, assignment(row.column, row.mode));
    }

    function missing(target) {
        return (targets.find(item => item.target === target)?.fields || []).filter(field => field.required && !automaticId(field) &&
            !assignments.some(row => row.target === target && row.field === field.name)).map(field => field.name);
    }

    function hasAutomaticId(target) {
        return targets.find(item => item.target === target)?.fields.some(field => automaticId(field) && !assignments.some(row => row.target === target && row.field === field.name));
    }

    function suggestedId(target) {
        const stem = (sourceId + "-" + target).toLowerCase().replace(/[^a-z0-9_.-]/g, "-").slice(0, 90);
        let version = 1;
        while (profiles.some(item => item.id === stem + "-v" + version)) version++;
        return stem + "-v" + version;
    }

    function accept() {
        try {
            const settings = Object.fromEntries(activeTargets.map(target => [target, { ...groups[target], id:groups[target].id.trim() || suggestedId(target) }]));
            const result = compileColumns(assignments,settings,targets,columns,sourceId);
            const accepted = onaccept(result, appliedHere);
            for (const item of accepted) groups[item.target].id = item.id;
            applied = accepted.map(item => item.id);
            baseline = JSON.stringify([assignments,groups]);
            ondirty?.(false);
            appliedSource = sourceId;
            error = "";
        } catch (reason) { error = reason.message; }
    }
</script>

<section class="panel" aria-label="Column mapping">
    <div class="section-heading"><div><h2>Column mapping</h2><p>CSV column → entity → field. Edit selected profiles here. {#if dirty}<strong class="text-brand">Unsaved changes</strong>{/if}</p></div><button class="secondary ml-auto" aria-expanded={expanded} onclick={() => expanded = !expanded}>{expanded ? "Collapse" : "Expand"} column mapping</button></div>
    <div hidden={!expanded}>
    <div class="rounded border border-line">
        <div class="grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_4.5rem] items-start gap-2.5 px-2.5 py-2 max-[820px]:grid-cols-2 bg-[var(--sidebar)] text-xs font-semibold text-muted max-[820px]:hidden"><span>CSV column</span><span>Entity</span><span>Field</span><span></span></div>
        {#each assignments as row (row.key)}
            {@const field = definition(row)}
            <div class="grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)_minmax(0,1fr)_4.5rem] items-start gap-2.5 px-2.5 py-2 max-[820px]:grid-cols-2 border-t border-line column-map-row">
                <div class="min-w-0"><strong class="field-name">{row.mode === "column" ? row.column : row.mode === "generate" ? "Generated ID" : "Constant"}</strong>{#if row.mode === "column"}<p class="muted break-all">{sample(row.column)}</p>{/if}</div>
                <Select label={row.column + " entity"} bind:value={() => row.target, value => chooseTarget(row.key,value)} options={targetOptions} {disabled}/>
                <Select label={row.column + " field"} bind:value={() => row.field, value => chooseField(row.key,value)} disabled={disabled || !row.target} options={[{value:"",label:"Choose field"},...destinationFields(row)]}/>
                <div class="grid grid-cols-2 gap-1"><button class="secondary h-8 px-0!" aria-label={"Add destination for " + row.column} onclick={() => duplicate(row)} {disabled}>+</button>{#if row.mode !== "column" || assignments.filter(item => item.column === row.column && item.mode === "column").length > 1}<button class="secondary h-8 px-0!" aria-label={"Remove assignment " + row.key} onclick={() => assignments = assignments.filter(item => item.key !== row.key)} {disabled}>×</button>{/if}</div>
                {#if field && row.mode !== "generate" && (row.mode === "constant" || field.convertTo === "datetime_utc" || (field.convertTo === "boolean" && row.mode === "column") || supportsReference(row.target,row.field))}
                    <details class="col-start-2 col-end-4 mt-0! min-w-0 max-[820px]:col-span-full max-[820px]:col-start-auto max-[820px]:col-end-auto" aria-label={row.column + " field settings"}>
                        <summary class="text-xs">{row.mode === "constant" ? "Constant" : field.convertTo === "datetime_utc" ? formats.find(format => format.value === row.sourceFormat)?.label : row.equalsEnabled ? "Equals " + row.equals : "Field settings"}</summary>
                        <div class="mt-2 grid min-w-0 grid-cols-2 items-end gap-2.5 max-[480px]:grid-cols-1">
                        {#if row.mode === "constant"}
                            {#if field.values?.length || field.convertTo === "boolean"}<label>Constant<Select label={row.target+"."+row.field+" constant"} bind:value={row.constant} options={[{value:"",label:"Choose value"},...(field.values || ["true","false"]).map(value=>({value,label:value}))]} {disabled}/></label>
                            {:else}<label>Constant<input bind:value={row.constant} {disabled}></label>{/if}
                        {/if}
                        {#if field.convertTo === "datetime_utc"}<label>Timestamp format<Select label={row.target+"."+row.field+" timestamp format"} bind:value={row.sourceFormat} options={formats} {disabled}/></label>{/if}
                        {#if field.convertTo === "boolean" && row.mode === "column"}<label class="check-label min-h-8"><input type="checkbox" bind:checked={row.equalsEnabled} {disabled}> Compare to value</label>{#if row.equalsEnabled}<label>True when equal to<CsvValueSelect bind:value={row.equals} {rows} {catalog} column={row.column} label="True when equal to" {disabled}/></label>{/if}{/if}
                        {#if supportsReference(row.target,row.field)}<label>External source namespace<input bind:value={row.referenceSourceSystem} placeholder="Empty = canonical ID" {disabled}></label>{/if}
                        </div>
                    </details>
                {/if}
            </div>
        {/each}
    </div>
    <div class="actions"><button class="secondary" onclick={() => assignments.push(assignment("","generate"))} {disabled}>+ Generated ID</button><button class="secondary" onclick={() => assignments.push(assignment("","constant"))} {disabled}>+ Constant</button></div>
    {#each activeTargets as target (target)}
        {@const group = groups[target]}
        {#if group}
            <details open class="mapping-settings">
                <summary>{target} profile settings {#if missing(target).length}<span class="mapping-missing"> · Missing: {missing(target).join(", ")}</span>{:else}<span class="text-brand"> · Required fields mapped</span>{/if}</summary>
                {#if hasAutomaticId(target)}<p class="text-brand mt-2">ID will be generated automatically (stable ID).</p>{/if}
                <div class="fields-grid">
                    <label>Profile ID<input bind:value={group.id} placeholder={suggestedId(target)} maxlength="100" {disabled}></label>
                    <label>Profile name<input bind:value={group.name} maxlength="200" {disabled}></label>
                    <label>Source revision<input bind:value={group.sourceRevision} maxlength="100" {disabled}></label>
                    <label>Source record ID column<Select label={target+" source record ID column"} bind:value={group.sourceRecordIdColumn} options={[{value:"",label:"Generated from dataset and row"},...columns.map(value=>({value,label:value}))]} {disabled}/></label>
                </div>
                <details open class="mt-2" aria-label={target + " row filters"}><summary class="text-xs">Row filters · {group.filters.length}</summary>
                <div class="subheading"><div><h3>Row filters</h3><p>Choose all allowed values in one filter per column. Only matching rows produce this entity.</p></div><button class="secondary" onclick={() => group.filters.push({column:"",values:""})} {disabled}>Add filter</button></div>
                {#each group.filters as filter,index (filter)}
                    <div class="grid grid-cols-[minmax(0,1fr)_minmax(0,2fr)_5rem] items-start gap-2.5 mb-2 max-[820px]:grid-cols-1"><label>CSV column<Select label={target+" filter "+(index+1)+" column"} bind:value={filter.column} onchange={() => { filter.values = ""; filter.originalValues = []; filter.initialText = ""; }} options={[{value:"",label:"Choose column"},...columns.map(value=>({value,label:value,disabled:group.filters.some(other=>other !== filter && other.column === value)}))]} {disabled}/></label><label>Allowed values<CsvValueSelect value={filter.originalValues ?? (filter.values ? filter.values.split(/\r?\n/) : [])} {rows} {catalog} column={filter.column} label={target+" allowed values"} multiple disabled={disabled || !filter.column} onvalueschange={values => { filter.originalValues = values; filter.initialText = values.join("\n"); filter.values = filter.initialText; }}/></label><button class="danger mt-[1.25rem] h-8" onclick={() => { groups[target].filters = groups[target].filters.filter((_, position) => position !== index); error = ""; }} {disabled}>Remove</button></div>
                {/each}
                </details>
            </details>
        {/if}
    {/each}
    {#if error}<p class="error mt-3" role="alert">{error}</p>{/if}
    {#if !sourceId}<p class="notice mt-3">Source required: register or select a data source above before adding mappings to the import plan.</p>{/if}
    <div class="actions"><button class="primary" onclick={accept} disabled={disabled || !sourceId || !activeTargets.length}>{appliedHere.length ? "Update import plan" : "Add to import plan"}</button></div>
    <p class="footnote">Apply changes before validating. Save modified profiles with the same ID, or use a new ID only for a distinct profile.</p>
    </div>
</section>
