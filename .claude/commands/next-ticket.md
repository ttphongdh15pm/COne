---
description: Suggest the next ticket to work on (no code)
---

Find the next ticket to work on in `docs/tickets/`. **Change no files, write no code.**

1. Read the frontmatter of every `docs/tickets/CT-*.md` file.
2. List the tickets that are `in-progress`, `review` or `blocked` (with the reason for blocked from "Open questions").
3. Pick candidates: `status: todo`, `type` other than `Non-tech`, every ticket in `depends_on` is `done`.
4. Sort by: lower `sprint` first, then `priority` (P0 before P1), then ticket code.
5. Answer briefly:
   - A table of the first 3–5 candidates: code, title, points, why it is ready
   - Recommend **one** ticket and say why in one sentence
   - `Non-tech` tickets that block technical tickets (if any), for the user to handle
   - The command to start: `/implement CT-xxx`

If no ticket is `done` yet and CT-000 is still `todo`, recommend CT-000.
