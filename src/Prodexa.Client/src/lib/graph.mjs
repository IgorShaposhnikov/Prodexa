// Lay out vertices once by distance from the root, preserving directed edges.
export function layout(graph) {
    const objects = new Map(graph.objects.map(item => [item.id, item]));
    const neighbors = new Map([...objects.keys()].map(id => [id, new Set()]));
    for (const edge of graph.relations) {
        if (!objects.has(edge.fromObjectId) || !objects.has(edge.toObjectId)) continue;
        neighbors.get(edge.fromObjectId).add(edge.toObjectId);
        neighbors.get(edge.toObjectId).add(edge.fromObjectId);
    }
    const levels = new Map();
    const queue = [];
    if (objects.has(graph.rootId)) {
        levels.set(graph.rootId, 0);
        queue.push(graph.rootId);
    }
    for (let i = 0; i < queue.length; i++) {
        const id = queue[i];
        for (const neighbor of [...neighbors.get(id)].sort()) {
            if (levels.has(neighbor)) continue;
            levels.set(neighbor, levels.get(id) + 1);
            queue.push(neighbor);
        }
    }
    const last = Math.max(0, ...levels.values()) + 1;
    const groups = new Map();
    for (const id of [...objects.keys()].sort()) {
        const level = levels.get(id) ?? last;
        if (!groups.has(level)) groups.set(level, []);
        groups.get(level).push(id);
    }
    const width = Math.max(600, ...[...groups.values()].map(ids => ids.length * 220 + 80));
    const height = Math.max(180, ...[...groups.keys()].map(level => level * 150 + 160));
    const positions = new Map();
    for (const [level, ids] of groups) {
        ids.forEach((id, index) => positions.set(id, { x: width / 2 + (index - (ids.length - 1) / 2) * 220, y: 80 + level * 150 }));
    }
    const nodes = [...positions].map(([id, position]) => ({ ...objects.get(id), ...position }));
    const edges = graph.relations.filter(edge => positions.has(edge.fromObjectId) && positions.has(edge.toObjectId)).map(edge => {
        const from = positions.get(edge.fromObjectId);
        const to = positions.get(edge.toObjectId);
        if (edge.fromObjectId === edge.toObjectId) {
            return { ...edge, path: "M " + (from.x + 55) + " " + (from.y - 28) + " C " + (from.x + 110) + " " + (from.y - 72) + ", " + (from.x + 110) + " " + (from.y + 72) + ", " + (from.x + 55) + " " + (from.y + 28) };
        }
        const dx = to.x - from.x, dy = to.y - from.y;
        const scale = 1 / Math.max(Math.abs(dx) / 82, Math.abs(dy) / 28);
        return { ...edge, path: "M " + (from.x + dx * scale) + " " + (from.y + dy * scale) + " L " + (to.x - dx * scale) + " " + (to.y - dy * scale) };
    });
    return { nodes, edges, width, height };
}
