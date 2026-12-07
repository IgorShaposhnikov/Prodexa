import { buildMapping, fieldState, editorState } from "./mapping.mjs";

// Only an entity's own required string ID can be synthesized implicitly.
export function automaticId(field) {
    return field.required && field.name === "id" && field.convertTo === "string";
}

// Convert source-first assignments into the existing one-profile-per-target contract.
export function compileColumns(assignments, groups, targets, columns, sourceId) {
    if (!sourceId.trim()) throw new Error("Choose or register the data source.");
    const active = assignments.filter(row => row.target || row.field);
    if (!active.length) throw new Error("Map at least one CSV column or additional value.");
    const byTarget = new Map();
    for (const row of active) {
        const target = targets.find(item => item.target === row.target);
        const field = target?.fields.find(item => item.name === row.field);
        if (!field) throw new Error("Choose a destination field for " + (row.column || row.mode) + ".");
        if (!byTarget.has(row.target)) byTarget.set(row.target, new Map());
        const fields = byTarget.get(row.target);
        if (fields.has(row.field)) throw new Error("Duplicate destination: " + row.target + "." + row.field);
        if (row.mode === "generate" && field.convertTo !== "string") throw new Error("Generated IDs require a string field.");
        if (!["column", "constant", "generate"].includes(row.mode)) throw new Error("Unknown value source.");
        fields.set(row.field, { ...fieldState(field), ...row });
    }

    const result = [];
    const ids = new Set();
    for (const [target, fields] of byTarget) {
        const group = groups[target];
        if (!group) throw new Error("Missing profile settings for " + target);
        const definition = targets.find(item => item.target === target);
        try {
            for (const field of definition.fields) {
                if (automaticId(field) && !fields.has(field.name)) {
                    fields.set(field.name, { ...fieldState(field), mode: "generate" });
                }
            }
            const mapping = buildMapping({ ...group, target, sourceSystem: sourceId }, definition.fields,
                Object.fromEntries(fields), group.filters || [], columns, true, true);
            if (ids.has(mapping.id)) throw new Error("Profile IDs must be unique.");
            ids.add(mapping.id);
            result.push(mapping);
        } catch (error) {
            throw new Error(target + ": " + error.message);
        }
    }
    return result;
}

/** Restore saved rules into the source-first editor without changing profile identity. */
export function restoreColumns(profiles, targets, columns, sourceId) {
    const assignments = [];
    const groups = Object.create(null);
    let key = 0;
    for (const item of profiles) {
        if (groups[item.target]) throw new Error("Select one profile per entity for column editing.");
        const state = editorState(item, targets, sourceId);
        groups[item.target] = { ...state.profile, filters: state.filters };
        for (const [field, row] of Object.entries(state.bindings)) {
            if (row.mode) assignments.push({ ...row, key: key++, target: item.target, field });
        }
    }
    const ordered = columns.flatMap(column => {
        const mapped = assignments.filter(row => row.mode === "column" && row.column === column);
        return mapped.length ? mapped : [{ ...fieldState({}), key: key++, mode: "column", column, target: "", field: "" }];
    });
    ordered.push(...assignments.filter(row => row.mode !== "column" || !columns.includes(row.column)));
    return { assignments: ordered, groups, nextId: key };
}
