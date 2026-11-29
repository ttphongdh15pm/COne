# ADR-0006: Word-style editing, content stored as sanitized HTML

- **Status:** Accepted
- **Date:** 2026-11-29
- **Ticket:** CT-040 (used by CT-030, CT-042, event descriptions)

## Context

TS-8 left open whether post content is stored as extended Markdown or sanitized HTML, to be settled in CT-040. The web comes first (ADR-0005),
most people writing announcements do not know Markdown, and FR-25 needs text colour, highlight, underline and tables: things standard Markdown lacks.

## Options

| Option | Pros | Cons |
| --- | --- | --- |
| **Word-style editing (RadzenHtmlEditor), stored as sanitized HTML** | Exactly what the user sees; keeps all FR-25 formatting; few conversions | The desktop app needs a library to show/edit HTML |
| Word-style editing, stored as Markdown | Compact, readable source | HTML ↔ Markdown conversion on every edit; colour and underline need custom syntax; formatting gets lost easily |
| Markdown editing with a toolbar | Easy on the desktop | Users see `**`, `#` symbols; less friendly |

## Decision

The user chose option 1 (2026-11-29). Content is stored as **HTML sanitized against a whitelist** on the server (HtmlSanitizer library):

- Posts, event descriptions (`Full` profile): paragraphs, bold, italic, underline, strikethrough, text and background colour (only `color`, `background-color`), `mark`,
  H1–H3, lists, tables, quotes, code blocks, inline code, `http`/`https`/`mailto` links.
- Comments (`Comment` profile): bold, italic, links, inline code.
- Links always get `rel="noopener noreferrer nofollow"` and open in a new tab. Everything else is removed (scripts, iframes, `on*`, `javascript:`, classes, foreign styles from Word).
- The server sanitizes on every save, and also sanitizes content pasted into the editor (Api `POST /api/content/clean`), so the editor, the view and email use the same HTML.
- A plain-text version (no tags) is derived from the HTML for search, previews and text email.

## Consequences

- The post content column changes from `body_markdown` to `body_html` (CT-030).
- TS-8 is updated to match; CT-040's "store Markdown" criterion changes accordingly.
- The desktop app (sprint 9) must pick an HTML display library for Avalonia and a compatible editor; recorded in a separate ADR when done.
- Comments later allowed `<span class="mention" data-user-id="…">` for @mentions (CT-070); the server checks every mention against current members.
