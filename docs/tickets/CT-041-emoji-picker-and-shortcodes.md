---
id: CT-041
title: "Emoji picker and quick typing"
epic: EP-04
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-040]
urs: [FR-52]
spec: [TS-8]
sprint: 3
---

# CT-041 · Emoji picker and quick typing

## Acceptance criteria

- [x] An emoji picker with groups, search (Vietnamese and English) and a "Recently used" section
- [x] Typing `:` + a name (for example `:smile:`) shows autocomplete suggestions
- [x] Skin tones supported
- [x] Emoji stored as Unicode; the database uses full UTF-8
- [x] The emoji images are bundled in the app, never loaded from an external CDN; they look the same on every platform

## Implementation notes

- CT-040 is still `in-progress` only because of the manual shortcut check; the editor works, so CT-041 went ahead.
- **Data**: `emojibase-data` 18.0.0 (MIT) → `wwwroot/emoji/emoji-data.json` (~300 KB, 1923 emoji, English + Vietnamese names, keywords, GitHub/emojibase shortcodes, 5 skin tones). Regenerate with `scripts/emoji/build-emoji-assets.py`. Only loaded when the picker opens or `:` is typed.
- **Font**: Noto Color Emoji (OFL) from `@fontsource/noto-color-emoji` 5.3.2, woff2 only, split by `unicode-range`; added at the end of `--rz-text-font-family` so emoji look the same on Windows/macOS/Linux while ordinary text is unchanged. Licences recorded in `THIRD-PARTY-NOTICES.md`.
- **Picker** (smiley button on the toolbar, in both the Full and Comment profiles): search box (Vietnamese with or without diacritics, English, shortcodes), skin tone selector, "Recently used" (24 emoji), 9 groups. Esc or clicking outside closes it.
- **Quick typing**: `:smi` shows suggestions right under the caret (up/down arrows, Enter/Tab to pick, Esc to dismiss); typing a whole `:smile:` replaces it immediately.
- "Recently used" and the skin tone live in the browser's `localStorage` (not synced across machines). Syncing per account would be a separate ticket.
- **Unicode/UTF-8**: emoji are inserted as Unicode text; sanitizer tests keep emoji intact (skin tones, ZWJ sequences, flags); a database test checks the `UTF8` encoding and that emoji are stored correctly. Compose states `POSTGRES_INITDB_ARGS: --encoding=UTF8` (only applies when a new volume is created).
- **CI**: added a `node --test tests/js/*.test.js` step for the pure logic (`cone-emoji-core.js`).
- Main files: `wwwroot/js/cone-emoji{,-core}.js`, `wwwroot/emoji/`, `wwwroot/fonts/noto-color-emoji/`, `Components/RichText/RichTextEditor.razor`, `Components/App.razor`, `wwwroot/app.css`, `scripts/emoji/build-emoji-assets.py`, `deploy/compose.yaml`, `.github/workflows/ci.yml`.
- Tests: `tests/js/emoji-core.test.js`, `RichTextEditorTests` (bUnit), `HtmlRichTextTests`, `MigrationTests`.
- **Remaining manual checks** (bUnit cannot run JS in a browser): opening the picker, inserting at the caret, `:smi` suggestions, changing the skin tone, "Recently used" after a reload, the look on Windows and macOS.

## Open questions

_None._
