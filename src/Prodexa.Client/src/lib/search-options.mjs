const collator = new Intl.Collator("en", { sensitivity: "base", numeric: true });

// A single letter navigates by initial letter; longer queries also match within names.
export function searchOptions(options, query) {
    const term = query.trim().toLowerCase();
    if (!term) return options;

    return options.flatMap(option => {
        const names = [option.label.toLowerCase(), String(option.value ?? "").toLowerCase()];
        if (names.some(name => name.startsWith(term))) return [{ option, rank: 0 }];
        if (term.length > 1 && names.some(name => name.includes(term))) return [{ option, rank: 1 }];
        return [];
    }).sort((a, b) => a.rank - b.rank || collator.compare(a.option.label, b.option.label))
        .map(item => item.option);
}
