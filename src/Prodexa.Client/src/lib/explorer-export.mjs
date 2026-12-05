// Quote every cell, preserve multiline strings and neutralize spreadsheet formula prefixes.
export function csvPage(columns, rows) {
    function cell(value) {
        let text = value == null ? "" : typeof value === "object" ? JSON.stringify(value) : String(value);
        if (typeof value === "string" && /^[\s]*[=+\-@\t\r]/.test(text)) text = "'" + text;
        return '"' + text.replaceAll('"','""') + '"';
    }
    return "\uFEFF" + [columns.map(cell).join(","),...rows.map(row => columns.map(column => cell(row[column])).join(","))].join("\r\n") + "\r\n";
}
