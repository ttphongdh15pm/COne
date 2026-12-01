---
id: CT-109
title: "Accessibility (WCAG 2.1 AA)"
epic: EP-11
type: NFR
priority: P1
points: 6
status: in-progress
depends_on: []
depends_note: "The UI stories"
urs: [NFR-08]
spec: [TS-8]
sprint: 8
---

# CT-109 · Accessibility (WCAG 2.1 AA)

## Acceptance criteria

- [ ] Colour contrast ≥ 4.5:1 for normal text
- [ ] Fully usable with the keyboard on the web and the desktop app
- [ ] Works with screen readers (NVDA, Narrator; VoiceOver on Safari)
- [ ] Images have alt text; Important/Urgent labels have text and do not rely on colour alone

## Implementation notes

### Plan (2026-12-01)

- **Scope:** the web app now. The desktop app does not exist yet (CT-014, sprint 9); its keyboard and screen-reader checks belong with its screens, which already need headless tests. Noted here so the criterion is not ticked for the desktop.
- **Automated checks (bUnit, `tests/COne.Web.Tests/Accessibility`):** a small checker run over the main pages and components with sample data:
  - every `img` has `alt`;
  - every button and link has a name a screen reader can say (text, `aria-label`, `aria-labelledby` or `title`), not counting icon ligatures (`rzi` icons read as words like "add") or `aria-hidden` parts;
  - every visible form field has a label (`label for`, a wrapping `label`, `aria-label`, `aria-labelledby` or `title`);
  - no `tabindex` above 0, no duplicate ids;
  - one `h1` per page.
  Whatever it finds on the pages gets fixed.
- **Contrast:** the colours COne sets itself live in `app.css` as `--cone-*` variables (secondary text, the Important and Urgent labels, focus ring); a test reads them and checks each pair is at least 4.5:1 (3:1 for the focus ring). Secondary text no longer relies on the theme's grey.
- **Keyboard:** a "Skip to content" link first in the page, a visible focus ring on every focusable element (`:focus-visible`), the main area as a `main` landmark. Radzen components bring their own keyboard support.
- **Screen readers:** page titles and the `lang` attribute exist; messages after an action are announced (`role="status"` / `role="alert"`). NVDA, Narrator and VoiceOver can only be checked by hand: steps at the end.
- **Important/Urgent:** already text plus an icon hidden from screen readers; a test makes sure the words are there, so colour is never the only sign.

## Open questions

_None._
