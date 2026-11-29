// "@name" suggestions in the comment editor (CT-070, FR-50). The browser never calls the Api: members are looked up by the
// Blazor component (SuggestMentionsAsync) through the circuit. A chosen member is inserted as
// <span class="mention" data-user-id="…">@Name</span>; the server checks it and writes the current name.
const TRIGGER = /(?:^|[\s(])@([^\s@]{1,40})$/u;

const states = new WeakMap();

function contentOf(root) {
    return root ? root.querySelector("[contenteditable=true], [contenteditable='']") : null;
}

function caretText() {
    const selection = window.getSelection();
    if (!selection || selection.rangeCount === 0 || !selection.isCollapsed || selection.anchorNode?.nodeType !== Node.TEXT_NODE) {
        return null;
    }
    return { node: selection.anchorNode, offset: selection.anchorOffset, before: selection.anchorNode.textContent.slice(0, selection.anchorOffset) };
}

function close(state) {
    state.box?.remove();
    state.box = null;
    state.match = null;
}

function escapeHtml(text) {
    return text.replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
}

function choose(state, position) {
    const match = state.match;
    if (!match) {
        return;
    }
    const member = match.members[position];
    close(state);
    const range = document.createRange();
    range.setStart(match.caret.node, match.caret.offset - match.length);
    range.setEnd(match.caret.node, match.caret.offset);
    const selection = window.getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    const html = `<span class="mention" data-user-id="${escapeHtml(member.userId)}">@${escapeHtml(member.displayName)}</span>&nbsp;`;
    // insertHTML keeps undo and raises the "input" event the editor listens to.
    document.execCommand("insertHTML", false, html);
}

function highlight(state, position) {
    const items = state.box?.querySelectorAll("[role=option]") || [];
    state.match.active = (position + items.length) % items.length;
    items.forEach((item, i) => item.setAttribute("aria-selected", String(i === state.match.active)));
}

async function update(state) {
    const caret = caretText();
    const found = caret && TRIGGER.exec(caret.before);
    if (!found) {
        close(state);
        return;
    }
    const query = found[1];
    const ticket = ++state.ticket;
    let members = [];
    try {
        members = await state.dotnet.invokeMethodAsync("SuggestMentionsAsync", query);
    } catch {
        members = [];
    }
    // A newer keystroke already asked again.
    if (ticket !== state.ticket) {
        return;
    }
    if (!members || members.length === 0) {
        close(state);
        return;
    }
    state.box?.remove();
    const box = document.createElement("ul");
    box.className = "cone-emoji-suggestions cone-mention-suggestions";
    box.setAttribute("role", "listbox");
    box.setAttribute("aria-label", state.labels.suggestions);
    members.forEach((member, position) => {
        const option = document.createElement("li");
        option.setAttribute("role", "option");
        option.textContent = `${member.displayName} · ${member.email}`;
        option.addEventListener("mousedown", event => {
            event.preventDefault();
            choose(state, position);
        });
        box.append(option);
    });
    const range = document.createRange();
    range.setStart(caret.node, caret.offset);
    const caretBox = range.getBoundingClientRect();
    const rootBox = state.root.getBoundingClientRect();
    box.style.left = `${Math.max(0, caretBox.left - rootBox.left)}px`;
    box.style.top = `${caretBox.bottom - rootBox.top + 4}px`;
    state.root.append(box);
    state.box = box;
    state.match = { caret, length: query.length + 1, members, active: 0 };
    highlight(state, 0);
}

export function attach(root, dotnet, labels) {
    const content = contentOf(root);
    if (!content || states.has(root)) {
        return;
    }
    const state = { root, content, dotnet, labels, box: null, match: null, ticket: 0 };
    states.set(root, state);
    content.addEventListener("input", event => {
        if (event.inputType === "insertText" || event.inputType === "deleteContentBackward") {
            update(state);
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
            event.stopImmediatePropagation();
            choose(state, state.match.active);
        } else if (event.key === "Escape") {
            event.preventDefault();
            close(state);
        }
    }, true);
    content.addEventListener("blur", () => setTimeout(() => close(state), 150));
}

export function detach(root) {
    const state = states.get(root);
    if (state) {
        close(state);
        states.delete(root);
    }
}
