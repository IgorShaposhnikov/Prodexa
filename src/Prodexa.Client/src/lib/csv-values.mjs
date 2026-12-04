import { csvRecords } from "./csv-sample.mjs";

// Cap the distinct values retained per column. The entire file is scanned, not just the preview.
export function collectCsvValues(text, limit = 100, maxValueLength = 512) {
    const records = csvRecords(text);
    const columns = records.next().value;
    if (!columns || columns.some(column => !column) || new Set(columns).size !== columns.length) {
        throw new Error("CSV headers must be nonempty and unique.");
    }
    const sets = columns.map(() => new Set());
    const truncated = columns.map(() => false);
    let rowCount = 0;
    for (const row of records) {
        rowCount++;
        if (row.length !== columns.length) throw new Error("CSV row " + rowCount + " has a different column count.");
        row.forEach((value, i) => {
            if (sets[i].has(value)) return;
            if (sets[i].size >= limit || value.length > maxValueLength) truncated[i] = true;
            else sets[i].add(value);
        });
    }
    return Object.fromEntries(columns.map((column,i) => [column,{values:[...sets[i]],truncated:truncated[i]}]));
}
