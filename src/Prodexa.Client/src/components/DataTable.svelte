<script>
    let { columns, rows, oninspect } = $props();
</script>

<div class="table-scroll">
    <table>
        <thead><tr>{#each columns as column}<th scope="col">{column}</th>{/each}{#if oninspect}<th scope="col">Details</th>{/if}</tr></thead>
        <tbody>
            {#each rows as row}
                <tr>{#each columns as column}<td title={row[column] == null ? "—" : String(row[column])}>{row[column] == null ? "—" : String(row[column])}</td>{/each}{#if oninspect}<td><button type="button" class="link" aria-label={"Inspect record " + (row.id ?? row.targetId ?? "")} onclick={() => oninspect(row)}>Inspect</button></td>{/if}</tr>
            {/each}
        </tbody>
    </table>
</div>
