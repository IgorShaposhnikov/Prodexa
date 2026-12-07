/**
 * Keep distinct canonical identifiers visible when catalog names collide.
 * Sort by name, then identifier, without mutating the catalog.
 */
export function catalogOptions(items) {
    const counts = new Map();
    for (const item of items) {
        const key = item.name.toLowerCase();
        counts.set(key, (counts.get(key) ?? 0) + 1);
    }

    return [...items]
        .sort((a, b) => a.name.localeCompare(b.name, "en", { sensitivity: "base" }) || a.id.localeCompare(b.id, "en"))
        .map(item => ({
            value: item.id,
            label: counts.get(item.name.toLowerCase()) > 1 ? item.name + " (" + item.id + ")" : item.name
        }));
}
