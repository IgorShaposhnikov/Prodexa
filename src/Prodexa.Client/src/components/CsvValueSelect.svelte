<script>
    import Select from "./Select.svelte";

    let { value = $bindable(""), rows, column, catalog, label, disabled = false, multiple = false, onvalueschange } = $props();
    let next = $state("");
    let values = $derived(multiple ? (Array.isArray(value) ? value : value === "" ? [] : value.split(/\r?\n/)) : [value]);
    let candidates = $derived([...new Set([...(catalog?.[column]?.values || rows.map(row => row[column]).filter(item => item != null)), ...values])]);
    let options = $derived(candidates.map(item => ({value:item,label:item === "" ? "(empty)" : item})));
    function add(item) {
        next = "";
        if (values.includes(item)) return;
        const updated = [...values,item];
        value = updated;
        onvalueschange?.(updated);
        next = "";
    }
    function remove(index) {
        const updated = values.filter((_,i) => i !== index);
        value = updated;
        onvalueschange?.(updated);
    }
</script>
<div class="min-w-0">
    {#if multiple}
        <div class="flex flex-wrap gap-1 mb-1">
            {#each values as item,index}
                <span class="inline-flex max-w-full items-center gap-1 rounded border border-line px-2 py-1 text-xs"><span class="break-all">{item === "" ? "(empty)" : item}</span><button type="button" class="text-muted hover:text-ink" aria-label={"Remove " + item} onclick={() => remove(index)} {disabled}>×</button></span>
            {/each}
        </div>
        <Select bind:value={next} options={[{value:"",label:"Add value…"},...options.filter(item => item.value !== "" && !values.includes(item.value))]} {label} {disabled} allowCustom onchange={add}/>
        {#if !values.includes("")}<button type="button" class="link mt-1 text-xs" onclick={() => add("")} {disabled}>Add empty value</button>{/if}
    {:else}
        <Select bind:value {options} {label} {disabled} allowCustom placeholder="Choose or type a value"/>
    {/if}
    {#if catalog?.[column]?.truncated}<small>Suggestions limited to 100 distinct short values; type others manually.</small>
    {:else if !catalog?.[column]}<small>Sample suggestions; other values can be typed manually.</small>{/if}
</div>
