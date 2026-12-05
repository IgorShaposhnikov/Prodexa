<script>
    import { Calendar } from "bits-ui";
    import { parseDate, today } from "@internationalized/date";
    let { label, value = $bindable("") } = $props();
    const inputId = $props.id();
    let open = $state(false);
    let calendarId = inputId + "-calendar";
    function parseDay(text) {
        try { return parseDate(text.slice(0,10)); }
        catch { return undefined; }
    }
    let day = $derived(parseDay(value));
    function choose(date) {
        if (!date) return;
        value = date.toString()+"T"+(value.slice(11,16) || "00:00");
        open = false;
    }
</script>
<div class="min-w-0 grid gap-1"><label for={inputId}>{label}</label>
    <div class="flex min-w-0 gap-1">
        <input id={inputId} placeholder="YYYY-MM-DDTHH:mm" bind:value required pattern="[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}"/>
        <button type="button" class="secondary shrink-0" aria-label={"Calendar for "+label} aria-expanded={open} aria-controls={calendarId} onclick={() => open = !open}>▦</button>
    </div>
    {#if open}
        <div id={calendarId} role="region" aria-label={"Choose date for "+label} class="relative z-10 max-w-full rounded border border-line bg-[var(--surface)] p-3 shadow-lg" onkeydown={event => {if (event.key === "Escape") open = false;}}>
                    <Calendar.Root type="single" value={day} onValueChange={choose} placeholder={day ?? today("UTC")} weekdayFormat="short">
                        {#snippet children({months,weekdays})}
                            <Calendar.Header class="mb-2 flex items-center justify-between gap-2">
                                <Calendar.PrevButton type="button" class="secondary" aria-label="Previous month">‹</Calendar.PrevButton>
                                <Calendar.Heading class="font-semibold"/>
                                <Calendar.NextButton type="button" class="secondary" aria-label="Next month">›</Calendar.NextButton>
                            </Calendar.Header>
                            {#each months as month}
                                <Calendar.Grid class="w-full">
                                    <Calendar.GridHead><Calendar.GridRow>{#each weekdays as weekday}<Calendar.HeadCell class="p-1 text-center">{weekday}</Calendar.HeadCell>{/each}</Calendar.GridRow></Calendar.GridHead>
                                    <Calendar.GridBody>{#each month.weeks as week}<Calendar.GridRow>{#each week as date}<Calendar.Cell {date} month={month.value} class="p-0! text-center"><Calendar.Day class="size-8 rounded hover:bg-[var(--selected)] data-[selected]:bg-brand data-[selected]:text-[var(--on-accent)] data-[outside-month]:opacity-40"/></Calendar.Cell>{/each}</Calendar.GridRow>{/each}</Calendar.GridBody>
                                </Calendar.Grid>
                            {/each}
                        {/snippet}
                    </Calendar.Root>
                    <p class="mt-2 text-xs">UTC · 24-hour time is editable in the field.</p>
                    <button type="button" class="secondary mt-2" onclick={() => open=false}>Close calendar</button>
                </div>
    {/if}
</div>
