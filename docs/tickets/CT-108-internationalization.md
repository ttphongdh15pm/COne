---
id: CT-108
title: "Internationalization (i18n)"
epic: EP-11
type: NFR
priority: P0
points: 3
status: in-progress
depends_on: [CT-002]
urs: [NFR-07]
spec: [TS-22, TS-23]
sprint: 1
---

# CT-108 · Internationalization (i18n)

## Description

The MVP supports Vietnamese (default) and English; the architecture allows adding a language with translation files only.

## Acceptance criteria

- [x] Every interface string lives in a language file, nothing hard-coded; code and comments in English only
- [x] Switching language in the desktop app changes the text immediately, without a restart
- [x] Switching language on the web changes the whole page and the choice is remembered (CT-016)
- [x] One set of translations shared by web and desktop; a new language only needs a `Strings.<code>.resx` file and its language code declared
- [x] A test blocks missing translations (every file has every key, no empty values)
- [x] Dates, times and numbers formatted for the chosen language
- [ ] The chosen language is saved to the user profile (`users.locale`) and reused next time the app opens (with CT-012)
- [ ] The Api returns error messages per `Accept-Language`
- [ ] Email and toasts in the recipient's language

## Implementation notes

- 2026-11-28: Desktop part done, CI green at `cc488b4`: `Localization/Localizer.cs`, `Localization/TrExtension.cs` (`{l:Tr Key}`), `Resources/Strings.resx` + `Strings.vi.resx`, a language selector in the main window, tests `LocalizationTests` and `MainWindowTests`. Design recorded in TS-22.
- 2026-11-28: Translations moved to the shared `COne.Localization` project for web and desktop (CI green at `8e7be1a`).
- Remaining: saving the choice to the profile (needs CT-010/CT-012), the Api and email side (done with CT-080).

## Open questions

_None._ (2026-11-28: the user approved the new wording of NFR-07; URS moved to v1.2.)
