// Keep the existing mapping format and preserve literal decimal precision as text.
export function fieldState(field, binding = {}) {
    return {
        mode: binding.generate ? "generate" : binding.column ? "column" : binding.constant != null ? "constant" : "",
        column: binding.column || "",
        constant: binding.constant == null ? "" : String(binding.constant),
        equals: binding.equals ?? "",
        equalsEnabled: binding.equals != null,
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
            if (field.convertTo === "boolean" && (row.equalsEnabled ?? Boolean(row.equals))) binding.equals = row.equals;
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
        const values = Array.isArray(row.originalValues) && row.values === row.initialText ? row.originalValues : row.values === "" ? [] : row.values.split(/\r?\n/);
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


// Parse numeric constants as their original text rather than rounding through IEEE 754.
export function parseMappingJson(text) {
    return JSON.parse(text, (key, value, context) => {
        if (key === "constant" && typeof value === "number") {
            if (context?.source) return context.source;
            if (!Number.isSafeInteger(value)) throw new Error("Write decimal and large numeric constants as JSON strings.");
            return String(value);
        }
        return value;
    });
}

function object(value, name) {
    if (!value || typeof value !== "object" || Array.isArray(value)) throw new Error(name + " must be an object.");
    return value;
}

function knownKeys(value, keys, name) {
    for (const key of Object.keys(value)) {
        if (!keys.includes(key)) throw new Error("Unknown " + name + " property: " + key);
    }
}

// Map JSON to the visual editor without silently discarding unsupported rules.
export function editorState(item, targets, sourceId) {
    object(item, "Mapping");
    knownKeys(item, ["id", "name", "sourceSystem", "target", "sourceRevision", "sourceRecordIdColumn", "fields", "filters"], "mapping");
    if (item.sourceSystem !== sourceId) throw new Error("Mapping source '" + item.sourceSystem + "' does not match selected source '" + sourceId + "'.");
    for (const key of ["id", "name", "target"]) {
        if (typeof item[key] !== "string" || !item[key].trim()) throw new Error("Specify mapping " + key + ".");
    }
    for (const key of ["sourceRevision", "sourceRecordIdColumn"]) {
        if (item[key] != null && typeof item[key] !== "string") throw new Error(key + " must be text.");
    }
    const fields = targets.find(target => target.target === item.target)?.fields;
    if (!fields) throw new Error("Unknown target model: " + item.target);
    const sourceFields = object(item.fields, "Mapping fields");
    const bindings = Object.fromEntries(fields.map(field => [field.name, fieldState(field)]));
    for (const [name, rule] of Object.entries(sourceFields)) {
        const field = fields.find(field => field.name === name);
        if (!field) throw new Error("Unknown target field: " + name);
        object(rule, "Field " + name);
        knownKeys(rule, ["column", "constant", "convertTo", "sourceFormat", "equals", "referenceSourceSystem", "generate"], "field");
        if (["column", "constant", "generate"].filter(key => rule[key] != null).length !== 1) throw new Error(name + " needs exactly one source value.");
        for (const key of ["column", "convertTo", "sourceFormat", "equals", "referenceSourceSystem", "generate"]) {
            if (rule[key] != null && typeof rule[key] !== "string") throw new Error(name + "." + key + " must be text.");
        }
        if (rule.constant != null && !["string", "number", "boolean"].includes(typeof rule.constant)) throw new Error(name + " needs a scalar constant.");
        if (rule.convertTo != null && rule.convertTo !== field.convertTo) throw new Error("Invalid conversion for " + name);
        if (rule.generate != null && (rule.generate !== "stable_id" || field.convertTo !== "string")) throw new Error("Invalid generated value for " + name);
        if (rule.equals != null && (field.convertTo !== "boolean" || rule.column == null)) throw new Error("Invalid comparison for " + name);
        if (rule.sourceFormat != null && (field.convertTo !== "datetime_utc" || !["iso8601", "utc_naive", "unix_seconds", "unix_milliseconds"].includes(rule.sourceFormat))) throw new Error("Invalid timestamp format for " + name);
        if (rule.referenceSourceSystem != null && (!supportsReference(item.target, name) || rule.generate != null)) throw new Error("Invalid external reference for " + name);
        bindings[name] = fieldState(field, rule);
        if (typeof rule.constant === "boolean" && field.convertTo === "string") bindings[name].constant = rule.constant ? "True" : "False";
    }
    const filters = Object.entries(object(item.filters ?? {}, "Filters")).map(([column, values]) => {
        if (!Array.isArray(values) || !values.length || values.some(value => typeof value !== "string")) throw new Error("Invalid allowed values for " + column);
        const initialText = values.join("\n");
        return { column, values: initialText, initialText, originalValues: values };
    });
    const profile = { id: item.id, name: item.name, target: item.target, sourceSystem: sourceId, sourceRevision: item.sourceRevision ?? "1", sourceRecordIdColumn: item.sourceRecordIdColumn ?? "" };
    return { profile, fields, bindings, filters };
}

export function normalizeMapping(item, targets, sourceId, columns = [], hasFile = false) {
    const state = editorState(item, targets, sourceId);
    return buildMapping(state.profile, state.fields, state.bindings, state.filters, columns, hasFile, true);
}

export function readSourcePackage(text) {
    const item = parseMappingJson(text);
    if (Array.isArray(item)) return { source: null, mappings: item };
    object(item, "Mapping JSON");
    if (Object.hasOwn(item, "mappings")) {
        knownKeys(item, ["source", "mappings"], "package");
        if (!Array.isArray(item.mappings) || !item.mappings.length) throw new Error("A source package needs at least one mapping.");
        if (item.source) {
            object(item.source, "Source");
            knownKeys(item.source, ["id", "name"], "source");
            if (typeof item.source.id !== "string" || typeof item.source.name !== "string" || !item.source.id.trim() || !item.source.name.trim()) throw new Error("Specify source ID and name.");
        }
        return item;
    }
    return { source: null, mappings: [item] };
}

// Header compatibility is not semantic validation; the API preview remains mandatory.
export function compatibleMapping(item, targets, columns) {
    try {
        normalizeMapping(item, targets, item.sourceSystem, columns, true);
        return true;
    } catch {
        return false;
    }
}

// Do not silently choose between different rules for the same destination.
export function suggestedProfiles(profiles, targets, columns) {
    const compatible = profiles.filter(item => compatibleMapping(item, targets, columns));
    const groups = new Map();
    for (const item of compatible) {
        const group = groups.get(item.target) || [];
        group.push(item);
        groups.set(item.target, group);
    }
    const selected = [...groups.values()].filter(group => group.length === 1).map(group => group[0]);
    // Only auto-order dependencies we know; preserve explicit user/package order otherwise.
    const equipment = selected.findIndex(item => item.target === "Equipment");
    const downtime = selected.findIndex(item => item.target === "Downtime");
    if (equipment > downtime && downtime >= 0) {
        selected.splice(downtime, 0, selected.splice(equipment, 1)[0]);
    }
    return selected.map(item => item.id);
}
