---
id: CT-042
title: "Basic formatting in comments"
epic: EP-04
type: Story
priority: P1
points: 3
status: done
depends_on: [CT-040]
urs: [FR-53]
spec: []
sprint: 7
---

# CT-042 · Basic formatting in comments

## Acceptance criteria

- [x] Comments support bold, italic, links, inline code, emoji
- [x] No headings, tables or text colour in comments
- [x] Links are detected automatically and show a preview of the page title (when it can be fetched)

## Implementation notes

- CT-040 is still `in-progress` only because of the manual shortcut check; the `Comment` profile exists since CT-040.
- **Formatting**: the `Comment` profile keeps bold, italic, links, inline code; removes headings, tables, text colour, underline (test `Comment_profile_keeps_only_bold_italic_links_and_inline_code`). The comment toolbar only has bold, italic, link, inline code and emoji (CT-041).
- **Automatic links**: when a comment is saved, the server turns `https://...`, `http://...`, `www....` in the text into links (`rel="noopener noreferrer nofollow"`, new tab); trailing punctuation is dropped, a closing bracket is kept when the link has an opening one; `<code>` and existing links are left alone. Announcements (Full profile) are unchanged.
- **Title previews**: settled by the user (2026-11-29) as **internet + internal domains allowed by the admin**. `LinkPreviewer` (Infrastructure) blocks SSRF: http/https on ports 80/443 only, no user:password; the target address is checked after DNS for every connection (redirects included, against DNS rebinding); internal addresses only for `LinkPreview:InternalHosts`; loopback/link-local/multicast always blocked; 5 seconds, 256 KB, 3 redirects; no proxy; in-memory cache. Endpoint `POST /api/content/link-previews` (≤ 5 links, 30 requests/minute/user).
- **Web**: `RichTextView ShowLinkPreviews="true"` shows title + domain cards for up to 3 links that have a title. There was no comment screen yet (CT-070), so CT-070 uses this component.
- Configuration: `LINK_PREVIEW_INTERNAL_HOSTS` in `deploy/.env` (see `docs/runbook.md` section 3).
- Main files: `Infrastructure/Content/{HtmlRichText,LinkPreviewer,LinkPreviewOptions}.cs`, `Application/Content/ILinkPreviewer.cs`, `Api/Endpoints/ContentEndpoints.cs`, `Api/Program.cs` (rate limiter), `Contracts/Content/LinkPreviewContracts.cs`, `Web/Components/RichText/{LinkPreviews.razor,LinkFinder.cs,RichTextView.razor}`, `deploy/compose.yaml`, `deploy/.env.example`.
- Tests: `HtmlRichTextTests`, `LinkPreviewerTests` (no network), `LinkPreviewEndpointTests` (Api, fake previewer), `LinkPreviewsTests` (bUnit).
- Remaining manual check: fetch the title of a real internet page and of a listed internal page with `compose up`.

## Open questions

_None._
