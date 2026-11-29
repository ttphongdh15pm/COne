---
id: CT-071
title: "Emoji reactions"
epic: EP-07
type: Story
priority: P0
points: 3
status: done
depends_on: [CT-041]
urs: [FR-50, FR-52]
spec: []
sprint: 6
---

# CT-071 · Emoji reactions

## Acceptance criteria

- [x] A quick reaction bar with 6 popular emoji + opening the full picker
- [x] Each person may add several different reactions to a post/comment; clicking again removes one
- [x] Hover/long-press shows who reacted

## Implementation notes

- **Rules**: a reaction is exactly one emoji (one grapheme, skin tones/ZWJ/flags/keycaps included; `EmojiText.IsSingleEmoji`), so text like "lol" is refused (400). Posting the same emoji again removes it. One person may leave at most 20 different emoji on one post or comment (409). Needs `React` (Member and above; Guests see reactions but cannot react). Only on published posts and their comments. No migration (the `reactions` table exists since `InitialSchema`, unique per target/user/emoji).
- **Who reacted**: each reaction carries its count, whether it is mine, and up to 20 names (mine first). Hover shows them as a tooltip; right-click or long-press (the `contextmenu` event) opens a small list, which also works on touch screens.
- **Web**: `ReactionBar` under every published post card and every comment: chips (emoji + count, outlined when mine, `aria-pressed`), a "+" button with the 6 quick emoji 👍 ❤️ 😂 😮 😢 🎉 and "More" opening the full emoji picker (`pick()` in `cone-emoji.js`, now usable without an editor; picker texts shared through `EmojiPickerOptions`).
- **Realtime**: post reactions raise the `Reactions` feed event, and the feed reloads only that post; comment reactions raise `Comments`, and the comment section reloads.
- Api: `POST .../posts/{id}/reactions`, `POST .../posts/{id}/comments/{commentId}/reactions` with `{ emoji }`; `PostResponse` and `CommentResponse` gain `Reactions`, `PostResponse`/`CommentListResponse` gain `CanReact`.
- Main files: `Domain/Posts/{Reaction,EmojiText}.cs`, `Application/Posts/{ReactionService,IReactionRepository}.cs`, `Infrastructure/.../ReactionRepository.cs`, `Api/Endpoints/{ReactionEndpoints,PostEndpoints,CommentEndpoints}.cs`, `Web/Components/Posts/{ReactionBar,PostCard,PostFeed,CommentSection}.razor`, `Web/Components/RichText/EmojiPickerOptions.cs`, `wwwroot/js/cone-emoji.js`.
- Tests: `PostTests` (emoji validation), `ReactionEndpointTests` (Api), `ReactionBarTests` (bUnit).
- Remaining manual checks (browser): the full picker opening under the reaction bar, long-press on a touch screen.

## Open questions

_None._
