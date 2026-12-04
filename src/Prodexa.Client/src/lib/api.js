export function url(path, values = {}) {
    const params = new URLSearchParams();
    for (const [key, value] of Object.entries(values)) {
        if (value !== undefined && value !== null && value !== "") params.set(key, String(value));
    }
    const query = params.toString();
    return "/api" + path + (query ? "?" + query : "");
}

export async function get(path, values, signal) {
    const response = await fetch(url(path, values), { signal, headers: { Accept: "application/json" } });
    return readResponse(response);
}

// Development exception pages can contain request headers and stack traces. Never render them.
export async function readResponse(response, parse = JSON.parse) {
    if (response.status >= 500) {
        throw new Error(`${response.status} — Server error. See the API console in Aspire for details.`);
    }
    const text = await response.text();
    let data;
    try { data = parse(text); } catch (error) {
        if (response.ok && parse !== JSON.parse) throw error;
        data = text;
    }
    if (!response.ok) {
        const detail = typeof data === "string" ? (/^\s*</.test(data) ? "Request failed." : data.slice(0, 1000)) : data?.detail || data?.title || JSON.stringify(data?.errors || data);
        throw new Error(response.status + (detail ? " — " + detail : ""));
    }
    return data;
}

export function objectPath(id, suffix = "") {
    return "/objects/" + encodeURIComponent(id) + suffix;
}

export async function catalog(path, signal) {
    const result = [];
    const limit = 500;
    for (let offset = 0; ; offset += limit) {
        const rows = await get(path, { offset, limit }, signal);
        result.push(...rows);
        if (rows.length < limit) return result;
    }
}

export function observationValue(item) {
    return item.numberValue ?? item.textValue ?? item.booleanValue ?? item.dateTimeValue ?? "—";
}
