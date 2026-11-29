---
id: CT-040
title: "Shared rich text editor component"
epic: EP-04
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-002]
urs: [FR-25]
spec: [TS-8]
sprint: 3
---

# CT-040 · Shared rich text editor component

## Description

One editor for announcements, event descriptions and comments, with a configurable toolbox.

## Acceptance criteria

- [x] Supports: bold, italic, underline, strikethrough, text colour, highlight, headings H1–H3, ordered/unordered lists, tables, quotes, code blocks, links
- [ ] Standard shortcuts (Ctrl/Cmd + B, I, U, K) and quick Markdown syntax (`**`, `#`, `-`)
- [x] Pasting from Word/browsers keeps basic formatting and removes foreign styles
- [x] Content stored as HTML sanitized against a whitelist (ADR-0006, chosen by the user on 2026-11-29 instead of Markdown); the server derives a plain-text version
- [x] Server-side sanitizing against XSS (whitelist of tags and attributes)
- [ ] Same look in the editor, the view and email

## Technical notes

See TS-8.

## Implementation notes

**Decision (2026-11-29)**: the user chose Word-style editing stored as sanitized HTML (ADR-0006). TS-8 is updated.

- Server: port `IRichText` (Application), `HtmlRichText` (Infrastructure, HtmlSanitizer 11.0.26) with two profiles, `Full` and `Comment`; plain text for search/previews; endpoint `POST /api/content/clean` to sanitize pasted content.
- Web: `RichTextEditor` (wraps `RadzenHtmlEditor`, toolbox per profile, quote/code block/inline code buttons), `RichTextView` (shows sanitized HTML), shared `.cone-rich-text` CSS for editing and viewing, module `wwwroot/js/cone-editor.js` (Ctrl/Cmd+K, Markdown-style quick typing).
- Ctrl/Cmd + B, I, U are handled by the browser in the editing area.

**Main files**: `docs/adr/0006-sanitized-html-content.md`, `src/COne.Application/Content/IRichText.cs`, `src/COne.Infrastructure/Content/HtmlRichText.cs`, `src/COne.Api/Endpoints/ContentEndpoints.cs`,
`src/COne.Contracts/Content/ContentContracts.cs`, `src/COne.Web/Components/RichText/*`, `src/COne.Web/wwwroot/js/cone-editor.js`, `src/COne.Web/wwwroot/app.css`.

**Tests**: `HtmlRichTextTests` (XSS, dangerous links, the whole FR-25 toolbox kept, Word markup cleaned, comment profile, empty content, plain text, emoji), `ContentEndpointTests` (Integration), `RichTextEditorTests` (bUnit). CI green at run 46211350029.

**Remaining (manual checks in a browser):** shortcuts and Markdown-style quick typing run in JavaScript, so bUnit cannot check them; email using the same HTML is checked when email is built (CT-08x).

## Open questions

_None._
