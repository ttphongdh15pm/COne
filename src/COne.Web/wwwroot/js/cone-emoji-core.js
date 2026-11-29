// Emoji search, shortcodes, skin tones and "recently used" (CT-041). No DOM here, so it is tested with node --test.
// Data rows come from wwwroot/emoji/emoji-data.json (scripts/emoji/build-emoji-assets.py):
// [unicode, group, English name, Vietnamese name, keywords, shortcodes, skin tones (5) or 0]

export const RECENT_LIMIT = 24;
export const SKIN_TONES = 5;

/** Lower case, no accents, "đ" as "d": "Cười" and "cuoi" match the same emoji. */
export function fold(text) {
    return (text || "")
        .normalize("NFD")
        .replace(/[̀-ͯ]/g, "")
        .replace(/đ/g, "d")
        .replace(/Đ/g, "d")
        .toLowerCase()
        .trim();
}

export function toEmoji(row) {
    const [unicode, group, en, vi, keywords, shortcodes, skins] = row;
    return {
        unicode,
        group,
        en,
        vi,
        shortcodes,
        skins: Array.isArray(skins) ? skins : null,
        search: fold([en, vi, keywords, ...shortcodes].join(" ")),
    };
}

export function load(rows) {
    const emoji = rows.map(toEmoji);
    const byUnicode = new Map();
    for (const item of emoji) {
        byUnicode.set(item.unicode, item);
        for (const skin of item.skins || []) {
            byUnicode.set(skin, item);
        }
    }
    return { emoji, byUnicode };
}

/** Emoji grouped for the picker; groups keep the order of the data. */
export function groups(index) {
    const result = new Map();
    for (const item of index.emoji) {
        if (!result.has(item.group)) {
            result.set(item.group, []);
        }
        result.get(item.group).push(item);
    }
    return result;
}

/**
 * Every word of the query must appear in the names, keywords or shortcodes (English or Vietnamese, accents optional).
 * Names that start with the query come first.
 */
export function search(index, query, limit = 200) {
    const words = fold(query).split(/\s+/).filter(Boolean);
    if (words.length === 0) {
        return [];
    }
    const matches = index.emoji.filter(item => words.every(word => item.search.includes(word)));
    const first = words[0];
    const rank = item => (fold(item.en).startsWith(first) || fold(item.vi).startsWith(first) || item.shortcodes.some(c => c.startsWith(first)) ? 0 : 1);
    return matches.map((item, position) => ({ item, position, rank: rank(item) }))
        .sort((a, b) => a.rank - b.rank || a.position - b.position)
        .slice(0, limit)
        .map(entry => entry.item);
}

/** Shortcode suggestions for ":smi" (without the colon). Exact codes first, then codes starting with the text. */
export function suggest(index, text, limit = 8) {
    const query = fold(text);
    if (query.length < 2 || !/^[a-z0-9_+\-]+$/.test(query)) {
        return [];
    }
    const scored = [];
    for (const item of index.emoji) {
        let best = null;
        for (const code of item.shortcodes) {
            const score = code === query ? 0 : code.startsWith(query) ? 1 : code.includes(query) ? 2 : null;
            if (score !== null && (best === null || score < best.score)) {
                best = { score, code };
            }
        }
        if (best) {
            scored.push({ item, ...best });
        }
    }
    return scored
        .sort((a, b) => a.score - b.score || a.code.length - b.code.length)
        .slice(0, limit)
        .map(({ item, code }) => ({ item, code }));
}

/** The emoji for a complete ":code:", or null. */
export function byShortcode(index, code) {
    const query = fold(code);
    return index.emoji.find(item => item.shortcodes.includes(query)) || null;
}

/** tone: 0 = default yellow, 1..5 = light to dark. Emoji without skin tones stay as they are. */
export function withTone(item, tone) {
    return tone >= 1 && tone <= SKIN_TONES && item.skins ? item.skins[tone - 1] : item.unicode;
}

/** Most recent first, no duplicates, at most RECENT_LIMIT. */
export function remember(recent, unicode) {
    return [unicode, ...(recent || []).filter(value => value !== unicode)].slice(0, RECENT_LIMIT);
}

/** Reads a stored list defensively: storage may be empty, blocked or hold something else. */
export function parseRecent(stored) {
    try {
        const value = JSON.parse(stored || "[]");
        return Array.isArray(value) ? value.filter(v => typeof v === "string").slice(0, RECENT_LIMIT) : [];
    } catch {
        return [];
    }
}
