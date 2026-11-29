# Third-party assets bundled in the repository

Assets checked into the repository (not NuGet packages, which carry their own licences).

| Asset | Version | Licence | Where | Rebuild |
| --- | --- | --- | --- | --- |
| [emojibase-data](https://github.com/milesj/emojibase) (emoji names in English and Vietnamese, groups, skin tones, shortcodes) | 18.0.0 | MIT, Copyright (c) 2017-present Miles Johnson | `src/COne.Web/wwwroot/emoji/emoji-data.json` (derived) | `scripts/emoji/build-emoji-assets.py` |
| [Noto Color Emoji](https://github.com/googlefonts/noto-emoji) via [@fontsource/noto-color-emoji](https://fontsource.org/fonts/noto-color-emoji) | 5.3.2 | SIL Open Font License 1.1 | `src/COne.Web/wwwroot/fonts/noto-color-emoji/` (licence text in `LICENSE` there) | `scripts/emoji/build-emoji-assets.py` |
