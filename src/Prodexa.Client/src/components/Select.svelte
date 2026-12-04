<script>
    import { Combobox } from "bits-ui";

    let { value = $bindable(""), options, label, disabled = false, onchange, id, class: className = "", allowCustom = false, placeholder = "Search…" } = $props();
    let query = $state("");
    const key = item => "value:" + String(item);
    let items = $derived(options.map(option => ({value:key(option.value), label:option.label, disabled:option.disabled ?? false})));
    let selected = $derived(options.find(option => option.value === value));
    let filtered = $derived(options.filter(option => option.label.toLowerCase().includes(query.toLowerCase()) || String(option.value).toLowerCase().includes(query.toLowerCase())));
    let custom = $derived(allowCustom && query !== "" && !options.some(option => option.value === query));

    function change(next) {
        const option = options.find(item => key(item.value) === next);
        if (option?.disabled || (!option && !allowCustom)) return;
        if (!option && !next.startsWith("value:")) return;
        const chosen = option ? option.value : next.slice(6);
        if (chosen === value) return;
        value = chosen;
        onchange?.(chosen);
        query = "";
    }
</script>

<Combobox.Root type="single" value={key(value)} {items} inputValue={selected?.label ?? String(value)} onValueChange={change} onOpenChange={open => { if (!open) query = ""; }} allowDeselect={false} {disabled}>
    <div class={"relative min-w-0 " + className}>
        <Combobox.Input {id} class="select-trigger h-8 pr-8" aria-label={label} {placeholder} oninput={event => query = event.currentTarget.value}/>
        <Combobox.Trigger class="absolute inset-y-0 right-0 flex w-8 items-center justify-center text-muted" aria-label={"Open " + label}>
            <svg viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true"><path d="m4 6 4 4 4-4"/></svg>
        </Combobox.Trigger>
    </div>
    <Combobox.Portal>
        <Combobox.Content class="select-menu min-w-0 w-[var(--bits-combobox-anchor-width)] max-h-[min(280px,var(--bits-combobox-content-available-height))]" sideOffset={4} align="start">
            <Combobox.Viewport>
                {#each filtered as option (key(option.value))}
                    <Combobox.Item value={key(option.value)} label={option.label} disabled={option.disabled ?? false} class="select-option data-[disabled]:cursor-not-allowed data-[disabled]:opacity-50">
                        <span class="min-w-0 break-all">{option.label}</span>
                        {#if option.value === value}<span aria-hidden="true">✓</span>{/if}
                    </Combobox.Item>
                {/each}
                {#if custom}<Combobox.Item value={key(query)} label={query} class="select-option">Use “{query}”</Combobox.Item>
                {:else if !filtered.length}<p class="px-2 py-2 text-xs text-muted">No matching values.</p>{/if}
            </Combobox.Viewport>
        </Combobox.Content>
    </Combobox.Portal>
</Combobox.Root>
