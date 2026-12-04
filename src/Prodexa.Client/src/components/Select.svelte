<script>
    import { Combobox } from "bits-ui";

    let { value = $bindable(""), options, label, disabled = false, onchange, id, class: className = "", allowCustom = false, placeholder = "Search…" } = $props();
    let open = $state(false);
    let query = $state("");
    // Null denotes no selection. An actual empty CSV string is a distinct selectable value.
    const key = item => item == null ? "" : "value:" + String(item);
    let items = $derived(options.map(option => ({value:key(option.value), label:option.label, disabled:option.disabled ?? false})));
    let selected = $derived(options.find(option => option.value === value));
    let filtered = $derived(options.filter(option => option.label.toLowerCase().includes(query.toLowerCase()) || String(option.value).toLowerCase().includes(query.toLowerCase())));
    let custom = $derived(allowCustom && query !== "" && !options.some(option => option.value === query));

    function change(next) {
        if (!next.startsWith("value:")) return;
        const option = options.find(item => key(item.value) === next);
        if (option?.disabled || (!option && !allowCustom)) return;
        const chosen = option ? option.value : next.slice(6);
        if (chosen === value) return;
        value = chosen;
        onchange?.(chosen);
        query = "";
        open = false;
    }

    function setOpen(next) {
        open = next;
        if (!next) query = "";
    }

    function clickInput(event) {
        if (disabled || open) return;
        query = "";
        open = true;
        event.currentTarget.select();
    }

    function search(event) {
        query = event.currentTarget.value;
        open = true;
    }
</script>

<Combobox.Root type="single" bind:value={() => key(value), change} bind:open={() => open, setOpen} {items} inputValue={open ? undefined : (selected?.label ?? String(value ?? ""))} allowDeselect={false} {disabled}>
    <div class={"relative min-w-0 " + className}>
        <Combobox.Input {id} class="select-trigger h-8 pr-8! truncate" aria-label={label} {placeholder} onclick={clickInput} oninput={search}/>
        <Combobox.Trigger class="absolute inset-y-0 right-0 flex w-8 items-center justify-center text-muted" aria-label={"Open " + label}>
            <svg viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true"><path d="m4 6 4 4 4-4"/></svg>
        </Combobox.Trigger>
    </div>
    <Combobox.Portal>
        <Combobox.Content class="z-50 w-[var(--bits-combobox-anchor-width)] min-w-0 rounded border border-line bg-[var(--surface)] p-1 text-ink shadow-lg" sideOffset={4} align="start">
            <Combobox.Viewport class="max-h-[min(280px,var(--bits-combobox-content-available-height,280px))] overflow-y-auto">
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
