<script>
    import Select from "./Select.svelte";

    let { value = $bindable(""), rows, column, catalog, label, disabled = false, multiple = false, onvalueschange } = $props();
    let values = $derived(multiple ? (Array.isArray(value) ? value : value === "" ? [] : value.split(/\r?\n/)) : [value]);
    let candidates = $derived([...new Set([...(catalog?.[column]?.values || rows.map(row => row[column]).filter(item => item != null)), ...values.filter(item => multiple || item !== "")])]);
    let options = $derived(candidates.map(item => ({value:item,label:item === "" ? "Blank CSV value" : item})));
    function add(item) {
        if (item == null || values.includes(item)) return;
        onvalueschange?.([...values,item]);
    }
    function remove(index) {
        onvalueschange?.(values.filter((_,i) => i !== index));
    }
</script>
<div class="min-w-0">
    {#if multiple}
        <Select bind:value={() => null, add} options={options.filter(item => !values.includes(item.value))} {label} {disabled} allowCustom placeholder="Choose or type another value"/>
        {#if values.length}
            <div class="mt-1 flex flex-wrap gap-1">
                {#each values as item,index (item)}
                    <span class="inline-flex max-w-full items-center gap-1 rounded border border-line px-2 py-1 text-xs"><span class="break-all">{item === "" ? "Blank CSV value" : item}</span><button type="button" class="text-muted hover:text-ink" aria-label={"Remove " + item} onclick={() => remove(index)} {disabled}>×</button></span>
                {/each}
            </div>
        {/if}
    {:else}
        <Select bind:value {options} {label} {disabled} allowCustom placeholder="Choose or type a value"/>
    {/if}
    {#if catalog?.[column]?.truncated}<small>Suggestions limited to 100 distinct short values; type others manually.</small>
    {:else if !catalog?.[column]}<small>Sample suggestions; other values can be typed manually.</small>{/if}
</div>
