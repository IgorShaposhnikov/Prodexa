// Keep the existing mapping format and preserve literal decimal precision as text.
export function fieldState(field, binding = {}) {
    return {
        mode: binding.generate ? "generate" : binding.column ? "column" : binding.constant != null ? "constant" : "",
        column: binding.column || "",
        constant: binding.constant == null ? "" : String(binding.constant),
        equals: binding.equals ?? "",
        sourceFormat: binding.sourceFormat || "iso8601",
        referenceSourceSystem: binding.referenceSourceSystem ?? ""
    };
}

export function supportsReference(target, field) {
    return (target === "ObjectRelation" && ["fromObjectId", "toObjectId"].includes(field))
        || (target === "ObjectParameter" && field === "objectId");
}

export function buildMapping(profile, fields, bindings, filters, columns, hasFile, validate = false) {
    const mapping = {
        id: profile.id.trim(),
        name: profile.name.trim(),
        sourceSystem: profile.sourceSystem.trim(),
        target: profile.target,
        sourceRevision: profile.sourceRevision.trim(),
        filters: Object.create(null),
        fields: Object.create(null)
    };
    if (validate && (!mapping.id || !mapping.name || !mapping.sourceSystem || !mapping.target || !mapping.sourceRevision)) {
        throw new Error("Fill in the profile ID, name, source system, target and revision.");
    }
    if (validate && !/^[A-Za-z0-9_.-]+$/.test(mapping.id)) {
        throw new Error("Use letters, numbers, dots, underscores or hyphens for the profile ID.");
    }
    function checkColumn(column, field) {
        if (validate && (!column || (hasFile && !columns.includes(column)))) {
            throw new Error("Select a valid CSV column for " + field + ".");
        }
    }
    if (profile.sourceRecordIdColumn) {
        mapping.sourceRecordIdColumn = profile.sourceRecordIdColumn;
        checkColumn(mapping.sourceRecordIdColumn, "source record ID");
    }
    for (const field of fields) {
        const row = bindings[field.name];
        if (!row?.mode) {
            if (validate && field.required) throw new Error("Required field " + field.name + " is not mapped.");
            continue;
        }
        const binding = { convertTo: field.convertTo };
        if (row.mode === "column") {
            binding.column = row.column;
            checkColumn(row.column, field.name);
            if (field.convertTo === "boolean" && row.equals) binding.equals = row.equals;
        } else if (row.mode === "constant") {
            if (validate && !row.constant && field.convertTo !== "string") throw new Error("Specify a constant for " + field.name + ".");
            binding.constant = row.constant;
        } else {
            binding.generate = "stable_id";
        }
        if (row.mode !== "generate") {
            if (field.convertTo === "datetime_utc") binding.sourceFormat = row.sourceFormat;
            if (supportsReference(profile.target, field.name) && row.referenceSourceSystem) binding.referenceSourceSystem = row.referenceSourceSystem;
        }
        mapping.fields[field.name] = binding;
    }
    for (const row of filters) {
        const values = row.values.split(/\r?\n/).filter(value => value !== "");
        checkColumn(row.column, "filter");
        if (validate && !values.length) throw new Error("Enter at least one allowed value for the filter.");
        if (row.column) {
            if (validate && Object.hasOwn(mapping.filters, row.column)) throw new Error("Only one filter per column is allowed.");
            mapping.filters[row.column] = values;
        }
    }
    return mapping;
}

export function signature(mapping) {
    function normalize(value) {
        if (Array.isArray(value)) return value.map(normalize);
        if (value && typeof value === "object") return Object.fromEntries(Object.keys(value).sort().map(key => [key, normalize(value[key])]));
        return value;
    }
    return JSON.stringify(normalize(mapping));
}
