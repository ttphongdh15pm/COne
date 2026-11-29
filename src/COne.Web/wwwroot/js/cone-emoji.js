// Emoji picker and ":name:" autocomplete for the rich text editor (CT-041, FR-52). Emoji are inserted as Unicode text;
// the bundled Noto Color Emoji font (wwwroot/fonts) draws them the same on every system. Search, shortcodes and
// "recently used" live in cone-emoji-core.js.
import * as core from "./cone-emoji-core.js";

const RECENT_KEY = "cone.emoji.recent";
const TONE_KEY = "cone.emoji.tone";
const DATA_URL = new URL("../emoji/emoji-data.json", import.meta.url);
const SHORTCODE = /(?:^|[\s(])(:([a-z0-9_+\-]{2,})(:?))$/i;

let indexPromise = null;

function loadIndex() {
    indexPromise ??= fetch(DATA_URL).then(r => r.json()).then(core.load).catch(error => {
        indexPromise = null;
        throw error;
    });
    return indexPromise;
}

// Browser storage is a per-browser convenience; it can be blocked, so every access is guarded.
function readStore(key) {
    try {
        return window.localStorage.getItem(key);
    } catch {
        return null;
    }
}

function writeStore(key, value) {
    try {
        window.localStorage.setItem(key, value);
    } catch {
        // Not saved; the picker still works.
    }
}

function contentOf(root) {
    return root ? root.querySelector("[contenteditable=true], [contenteditable='']") : null;
}

function name(item, options) {
    return options.language === "vi" ? item.vi : item.en;
}

// The toolbar takes the focus away, so the caret is remembered while the user types or clicks in the text.
function trackSelection(state) {
    const save = () => {
        const selection = window.getSelection();
        if (selection && selection.rangeCount > 0 && state.content.contains(selection.anchorNode)) {
            state.range = selection.getRangeAt(0).cloneRange();
        }
    };
    document.addEventListener("selectionchange", save);
    return () => document.removeEventListener("selectionchange", save);
}

function insert(state, text, replace) {
    state.content.focus();
    const selection = window.getSelection();
    let range = replace || state.range;
    if (!range || !state.content.contains(range.startContainer)) {
        range = document.createRange();
        range.selectNodeContents(state.content);
        range.collapse(false);
    }
    selection.removeAllRanges();
    selection.addRange(range);
    // insertText keeps undo working and raises the "input" event the editor listens to.
    document.execCommand("insertText", false, text);
    state.range = selection.getRangeAt(0).cloneRange();
}

function element(tag, props = {}, children = []) {
    const node = Object.assign(document.createElement(tag), props);
    for (const child of children) {
        node.append(child);
    }
    return node;
}

function emojiButton(item, glyph, options, onPick) {
    const button = element("button", { type: "button", className: "cone-emoji-option", textContent: glyph, title: name(item, options) });
    button.setAttribute("aria-label", name(item, options));
    button.addEventListener("click", () => onPick(item));
    return button;
}

function closePicker(state) {
    state.picker?.remove();
    state.picker = null;
    state.cleanupPicker?.();
    state.cleanupPicker = null;
    const onClose = state.onClose;
    state.onClose = null;
    onClose?.();
}

async function openPicker(state) {
    if (state.picker) {
        closePicker(state);
        return;
    }
    const { options } = state;
    const labels = options.labels;
    const picker = element("div", { className: "cone-emoji-picker" });
    picker.setAttribute("role", "dialog");
    picker.setAttribute("aria-label", labels.title);
    const searchBox = element("input", { type: "search", className: "rz-textbox cone-emoji-search", placeholder: labels.search });
    searchBox.setAttribute("aria-label", labels.search);
    const tone = element("select", { className: "rz-dropdown cone-emoji-tone", title: labels.skinTone });
    tone.setAttribute("aria-label", labels.skinTone);
    labels.tones.forEach((text, value) => tone.append(element("option", { value: String(value), textContent: text })));
    tone.value = readStore(TONE_KEY) || "0";
    const body = element("div", { className: "cone-emoji-body" });
    picker.append(element("div", { className: "cone-emoji-header" }, [searchBox, tone]), body);
    state.root.append(picker);
    state.picker = picker;

    const onKey = event => {
        if (event.key === "Escape") {
            event.preventDefault();
            closePicker(state);
            state.content?.focus();
        }
    };
    const onOutside = event => {
        if (!picker.contains(event.target) && !event.target.closest?.("[data-cone-emoji-tool]")) {
            closePicker(state);
        }
    };
    picker.addEventListener("keydown", onKey);
    document.addEventListener("mousedown", onOutside);
    state.cleanupPicker = () => document.removeEventListener("mousedown", onOutside);

    let index;
    try {
        index = await loadIndex();
    } catch {
        body.textContent = labels.loadFailed;
        return;
    }

    const pick = item => {
        const glyph = core.withTone(item, Number(tone.value));
        writeStore(RECENT_KEY, JSON.stringify(core.remember(core.parseRecent(readStore(RECENT_KEY)), item.unicode)));
        if (state.onChoose) {
            state.onChoose(glyph);
            closePicker(state);
        } else {
            closePicker(state);
            insert(state, glyph);
        }
    };

    const section = (title, items) => {
        const grid = element("div", { className: "cone-emoji-grid" });
        grid.setAttribute("role", "group");
        grid.setAttribute("aria-label", title);
        for (const item of items) {
            grid.append(emojiButton(item, core.withTone(item, Number(tone.value)), options, pick));
        }
        return element("section", {}, [element("h4", { className: "cone-emoji-group", textContent: title }), grid]);
    };

    const render = () => {
        body.replaceChildren();
        const query = searchBox.value;
        if (query.trim()) {
            const found = core.search(index, query);
            body.append(found.length ? section(labels.results, found) : element("p", { className: "cone-emoji-empty", textContent: labels.noResults }));
            return;
        }
        const recent = core.parseRecent(readStore(RECENT_KEY)).map(u => index.byUnicode.get(u)).filter(Boolean);
        if (recent.length) {
            body.append(section(labels.recent, recent));
        }
        for (const [group, items] of core.groups(index)) {
            body.append(section(labels.groups[group] || String(group), items));
        }
    };

    searchBox.addEventListener("input", render);
    tone.addEventListener("change", () => {
        writeStore(TONE_KEY, tone.value);
        render();
    });
    render();
    searchBox.focus();
}

// ":smi" shows suggestions under the caret; Enter or Tab takes the highlighted one, and a finished ":smile:" is
// replaced right away.
function closeSuggestions(state) {
    state.suggestions?.remove();
    state.suggestions = null;
    state.match = null;
}

function textBeforeCaret() {
    const selection = window.getSelection();
    if (!selection || selection.rangeCount === 0 || !selection.isCollapsed || selection.anchorNode?.nodeType !== Node.TEXT_NODE) {
        return null;
    }
    return { node: selection.anchorNode, offset: selection.anchorOffset, before: selection.anchorNode.textContent.slice(0, selection.anchorOffset) };
}

function rangeFor(caret, length) {
    const range = document.createRange();
    range.setStart(caret.node, caret.offset - length);
    range.setEnd(caret.node, caret.offset);
    return range;
}

function choose(state, position) {
    const match = state.match;
    if (!match) {
        return;
    }
    const { item } = match.list[position];
    const glyph = core.withTone(item, Number(readStore(TONE_KEY) || "0"));
    writeStore(RECENT_KEY, JSON.stringify(core.remember(core.parseRecent(readStore(RECENT_KEY)), item.unicode)));
    closeSuggestions(state);
    insert(state, glyph, rangeFor(match.caret, match.length));
}

function highlight(state, position) {
    const items = state.suggestions?.querySelectorAll("[role=option]") || [];
    state.match.active = (position + items.length) % items.length;
    items.forEach((item, i) => item.setAttribute("aria-selected", String(i === state.match.active)));
}

async function updateSuggestions(state) {
    const caret = textBeforeCaret();
    const found = caret && SHORTCODE.exec(caret.before);
    if (!found) {
        closeSuggestions(state);
        return;
    }
    const index = await loadIndex().catch(() => null);
    if (!index) {
        return;
    }
    const [, typed, code, closing] = found;
    if (closing) {
        const exact = core.byShortcode(index, code);
        closeSuggestions(state);
        if (exact) {
            insert(state, core.withTone(exact, Number(readStore(TONE_KEY) || "0")), rangeFor(caret, typed.length));
        }
        return;
    }
    const list = core.suggest(index, code);
    if (!list.length) {
        closeSuggestions(state);
        return;
    }
    state.suggestions?.remove();
    const box = element("ul", { className: "cone-emoji-suggestions" });
    box.setAttribute("role", "listbox");
    box.setAttribute("aria-label", state.options.labels.suggestions);
    list.forEach(({ item, code: shortcode }, position) => {
        const option = element("li", { textContent: `${core.withTone(item, Number(readStore(TONE_KEY) || "0"))} :${shortcode}:` });
        option.setAttribute("role", "option");
        option.addEventListener("mousedown", event => {
            event.preventDefault();
            choose(state, position);
        });
        box.append(option);
    });
    const caretBox = rangeFor(caret, 0).getBoundingClientRect();
    const rootBox = state.root.getBoundingClientRect();
    box.style.left = `${Math.max(0, caretBox.left - rootBox.left)}px`;
    box.style.top = `${caretBox.bottom - rootBox.top + 4}px`;
    state.root.append(box);
    state.suggestions = box;
    state.match = { caret, length: typed.length, list, active: 0 };
    highlight(state, 0);
}

const states = new WeakMap();

export function attach(root, options) {
    const content = contentOf(root);
    if (!content || states.has(root)) {
        return;
    }
    const state = { root, content, options, range: null, picker: null, suggestions: null, match: null };
    states.set(root, state);
    state.stopTracking = trackSelection(state);
    const tool = root.querySelector(`[title="${CSS.escape(options.labels.title)}"]`);
    tool?.setAttribute("data-cone-emoji-tool", "");

    content.addEventListener("input", event => {
        if (event.inputType === "insertText" || event.inputType === "deleteContentBackward") {
            updateSuggestions(state);
        }
    });
    content.addEventListener("keydown", event => {
        if (!state.match) {
            return;
        }
        if (event.key === "ArrowDown" || event.key === "ArrowUp") {
            event.preventDefault();
            highlight(state, state.match.active + (event.key === "ArrowDown" ? 1 : -1));
        } else if (event.key === "Enter" || event.key === "Tab") {
            event.preventDefault();
            choose(state, state.match.active);
        } else if (event.key === "Escape") {
            event.preventDefault();
            closeSuggestions(state);
        }
    });
    content.addEventListener("blur", () => setTimeout(() => closeSuggestions(state), 150));
}

export function open(root) {
    const state = states.get(root);
    if (state) {
        openPicker(state);
    }
}

/**
 * A picker that is not tied to an editor (reactions, CT-071): opens inside <paramref name="container"/> and resolves with
 * the chosen emoji, or null when closed without a choice.
 */
export function pick(container, options) {
    return new Promise(resolve => {
        let chosen = false;
        const state = {
            root: container,
            content: null,
            options,
            picker: null,
            onChoose: glyph => {
                chosen = true;
                resolve(glyph);
            },
            onClose: () => {
                if (!chosen) {
                    resolve(null);
                }
            },
        };
        openPicker(state);
    });
}

export function detach(root) {
    const state = states.get(root);
    if (state) {
        closePicker(state);
        closeSuggestions(state);
        state.stopTracking();
        states.delete(root);
    }
}
