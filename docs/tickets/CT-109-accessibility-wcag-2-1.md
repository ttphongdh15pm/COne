---
id: CT-109
title: "Accessibility (WCAG 2.1 AA)"
epic: EP-11
type: NFR
priority: P1
points: 6
status: review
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
- [x] Images have alt text; Important/Urgent labels have text and do not rely on colour alone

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

### Done (2026-12-01)

- `tests/COne.Web.Tests/Accessibility`: `AccessibilityChecker` and `PageAccessibilityTests` (12 pages, the layout parts, the skip link, Important/Urgent in words, the checker's own cases, contrast of the `--cone-*` colours).
- Found and fixed on the pages: check boxes without a spoken name (channels, composer; Radzen 13 needs `AriaLabel`), file pickers and search or name boxes with only a placeholder, the post page without an `h1` (the post's title is now the page heading).
- `app.css`: `--cone-*` colours (secondary text #595959 is 7:1 on white; Important #5c3c00 on #fff1cc; Urgent white on #b3261e), the theme's grey text pointed at the darker value, a focus ring on every focusable element, the skip link. `MainLayout`: "Skip to content" and `<main id="main-content">`.
- Criteria status:
  - Contrast: COne's own colours are checked by a test. The Radzen theme's own colours (buttons, links, inputs) need one pass with a contrast checker in the browser (for example the browser's DevTools or the WebAIM checker) on the pages above.
  - Keyboard: on the web, skip link, focus ring, no positive tabindex, Radzen keyboard support; still to try by hand: every page with Tab, Shift+Tab, Enter, Space, Escape in dialogs, the emoji picker and the editor (shortcuts are CT-040's open check). The desktop app is checked when it is built (CT-014).
  - Screen readers: by hand with NVDA (Firefox or Chrome on Windows), Narrator (Edge) and VoiceOver (Safari): the page title is read on navigation, headings and landmarks list correctly, buttons and fields say what they do, the Important/Urgent words are read, messages after Save/Lock/Report are announced.
- Review fixes:
  - The checker also covers ARIA widgets (Radzen's dropdown `combobox`, radio groups, the editor's `contenteditable`), elements that can take focus inside `aria-hidden`, and `aria-labelledby` that points nowhere.
  - Labels: language picker, importance, a member's role and guest end date (with the member's name), channel rows (with the channel's name), visibility group, the editor (post body, comment, reply, edit: `role="textbox"`, `aria-multiline`, `aria-label` set by `cone-editor.js` from `data-editor-label`).
  - The skip link moves focus to `<main>` (a plain `#main-content` would navigate home because of `<base href="/">`); the menu is a `nav` landmark, the header `banner`.
  - The theme's state colours (danger, success, info, warning) carried white badge text at 2.2-3.7:1; they are replaced by AA shades (`--cone-danger` and so on), checked by the contrast test, together with the skip link. Archived channels use the darker grey.
  - Pinned posts say "Pinned" to screen readers; the report form's and the reactions' error messages are announced (`role="alert"`); the unread badge's count is part of the button's name.
- Left for later (minor): heading levels jump from the page's h1 to the cards' h3; the native language names have no `lang`; after sending a report or opening "who reacted", focus is not moved; more pages and states (open forms, errors) could join the automatic check.
- Seen once each on CI and passed on rerun, not caused by this ticket: `PostPagesTests.Moderators_schedule_a_draft_in_their_time_zone` (the editor's JS call did not complete in time) and `FileScanTests` (upload completion answered 500, SeaweedFS in the test container). Worth a small ticket to make them reliable.
- Changed files: `src/COne.Web/wwwroot/app.css`, `wwwroot/js/cone-editor.js`, `Components/Layout/MainLayout.razor`, `Layout/LanguagePicker.razor`, `RichText/RichTextEditor.razor`, `Posts/CommentSection.razor`, `Posts/ReactionBar.razor`, `Moderation/ReportForm.razor`, `Communities/CommunityEditor.razor`, `Communities/ChannelList.razor`, `Pages/Home.razor`, `Pages/Communities/CommunityDetail.razor`, `Posts/PostCard.razor`, `Pages/Posts/PostDetail.razor`, `Pages/Posts/PostComposer.razor`, `Pages/Communities/ChannelManager.razor`, `Pages/Communities/CommunityMembers.razor`, `Communities/InvitePanel.razor`, `Communities/CoverImageUpload.razor`; resx (4 keys); `tests/COne.Web.Tests/Accessibility/*`.

## Open questions

_None._
