// Keyboard help for the rich text editor (CT-040, TS-8): Ctrl/Cmd+K opens the link tool, and Markdown-style
// shortcuts turn "# ", "## ", "### ", "- ", "1. ", "> ", "``` " at the start of a line and "**text**" into formatting.
// Bold, italic and underline (Ctrl/Cmd+B, I, U) are handled by the browser itself.

const blockRules = [
    [/^###[\s ]$/, "formatBlock", "<h3>"],
    [/^##[\s ]$/, "formatBlock", "<h2>"],
    [/^#[\s ]$/, "formatBlock", "<h1>"],
    [/^>[\s ]$/, "formatBlock", "<blockquote>"],
    [/^```[\s ]$/, "formatBlock", "<pre>"],
    [/^[-*][\s ]$/, "insertUnorderedList", null],
    [/^1[.)][\s ]$/, "insertOrderedList", null],
];

function contentOf(root) {
    return root ? root.querySelector("[contenteditable=true], [contenteditable='']") : null;
}

function notifyChanged(content) {
    // Radzen reads the editor value on "input"; a plain Event has no inputType, so our own handler ignores it.
    content.dispatchEvent(new Event("input", { bubbles: true }));
}

function caretText() {
    const selection = window.getSelection();
    if (!selection || selection.rangeCount === 0 || !selection.isCollapsed) {
        return null;
    }
    const node = selection.anchorNode;
    if (!node || node.nodeType !== Node.TEXT_NODE) {
        return null;
    }
    return { selection, node, before: node.textContent.slice(0, selection.anchorOffset) };
}

function isFirstTextOfBlock(node) {
    let current = node;
    while (current && current.previousSibling === null && current.parentElement && !/^(P|DIV|LI|H[1-6]|BLOCKQUOTE|PRE)$/.test(current.parentElement.tagName)) {
        current = current.parentElement;
    }
    return current && current.previousSibling === null;
}

function applyBlockShortcut(content) {
    const caret = caretText();
    if (!caret || !isFirstTextOfBlock(caret.node)) {
        return;
    }
    for (const [pattern, command, value] of blockRules) {
        if (pattern.test(caret.before)) {
            caret.node.textContent = caret.node.textContent.slice(caret.before.length);
            const range = document.createRange();
            range.setStart(caret.node, 0);
            range.collapse(true);
            caret.selection.removeAllRanges();
            caret.selection.addRange(range);
            document.execCommand(command, false, value);
            notifyChanged(content);
            return;
        }
    }
}

function applyBoldShortcut(content) {
    const caret = caretText();
    const match = caret && /\*\*([^*\n]+)\*\*$/.exec(caret.before);
    if (!match) {
        return;
    }
    const end = caret.before.length;
    const start = end - match[0].length;
    const range = document.createRange();
    range.setStart(caret.node, start);
    range.setEnd(caret.node, end);
    range.deleteContents();
    const strong = document.createElement("strong");
    strong.textContent = match[1];
    range.insertNode(strong);
    const after = document.createTextNode("​");
    strong.after(after);
    const caretRange = document.createRange();
    caretRange.setStart(after, 1);
    caretRange.collapse(true);
    caret.selection.removeAllRanges();
    caret.selection.addRange(caretRange);
    notifyChanged(content);
}

export function attach(root, options) {
    const content = contentOf(root);
    if (!content || content.dataset.coneEditor) {
        return;
    }
    content.dataset.coneEditor = "1";

    // CT-109: Radzen's editable div has no role or name; screen readers would only say "editable".
    content.setAttribute("role", "textbox");
    content.setAttribute("aria-multiline", "true");
    if (options && options.label) {
        content.setAttribute("aria-label", options.label);
    }

    content.addEventListener("keydown", event => {
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k" && options && options.linkTitle) {
            const button = root.querySelector(`[title="${CSS.escape(options.linkTitle)}"]`);
            if (button) {
                event.preventDefault();
                button.click();
            }
        }
    });

    content.addEventListener("input", event => {
        if (event.inputType !== "insertText") {
            return;
        }
        if (event.data === " ") {
            applyBlockShortcut(content);
        } else if (event.data === "*") {
            applyBoldShortcut(content);
        }
    });
}

// Wraps the selected text in an inline element (inline code has no built-in browser command).
export function wrapSelection(root, tagName) {
    const content = contentOf(root);
    const selection = window.getSelection();
    if (!content || !selection || selection.rangeCount === 0 || selection.isCollapsed) {
        return;
    }
    const range = selection.getRangeAt(0);
    if (!content.contains(range.commonAncestorContainer)) {
        return;
    }
    const element = document.createElement(tagName);
    element.textContent = range.toString();
    range.deleteContents();
    range.insertNode(element);
    selection.removeAllRanges();
    notifyChanged(content);
}
