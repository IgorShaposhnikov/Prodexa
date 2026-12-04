<script>
    import { Select } from "bits-ui";

    let { value = $bindable(""), options, label, disabled = false, onchange, id, class: className = "" } = $props();
    const key = item => "value:" + String(item);
    let selected = $derived(options.find(item => item.value === value));

    function change(next) {
        const option = options.find(item => key(item.value) === next);
        if (!option) return;
        value = option.value;
        onchange?.(value);
    }
</script>

<Select.Root type="single" value={key(value)} onValueChange={change} {disabled}>
    <Select.Trigger {id} class={"select-trigger " + className} aria-label={label}>
        <span class="truncate">{selected?.label ?? String(value)}</span>
        <svg viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" stroke-width="1.5" aria-hidden="true"><path d="m4 6 4 4 4-4"/></svg>
    </Select.Trigger>
    <Select.Portal>
        <Select.Content class="select-menu" sideOffset={4} align="start">
            <Select.Viewport>
                {#each options as option (key(option.value))}
                    <Select.Item value={key(option.value)} label={option.label} class="select-option">
                        <span class="min-w-0 truncate">{option.label}</span>
                        {#if option.value === value}<span aria-hidden="true">✓</span>{/if}
                    </Select.Item>
                {/each}
            </Select.Viewport>
        </Select.Content>
    </Select.Portal>
</Select.Root>
