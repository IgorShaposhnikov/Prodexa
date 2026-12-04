<script>
    let { columns, rows } = $props();
</script>

<div class="table-scroll">
    <table>
        <thead><tr>{#each columns as column}<th scope="col">{column}</th>{/each}</tr></thead>
        <tbody>
            {#each rows as row}
                <tr>{#each columns as column}<td title={row[column] == null ? "—" : String(row[column])}>{row[column] == null ? "—" : String(row[column])}</td>{/each}</tr>
            {/each}
        </tbody>
    </table>
</div>
