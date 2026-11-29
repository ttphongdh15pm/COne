---
description: Draft a new ticket from a request
argument-hint: <request description>
---

Draft a new ticket for: **$ARGUMENTS**

1. Look for the related requirement in `docs/URS.md`. If no URS code matches, say so clearly: it may be a new requirement the user has to add to the URS.
2. Pick the code: the next number in the group of the matching epic (see the table in `docs/tickets/README.md`). Never reuse an existing code, including those in `backlog-phase2.md`.
3. Create the file from `docs/tickets/_template.md`. Acceptance criteria must be verifiable, with numbers where possible.
4. Fill in `depends_on`, `spec`, `urs`, `points`, `sprint`.
5. Add a row to the "Ticket list" table in `docs/tickets/README.md` and update the epic's totals row.
6. Show the draft to the user before committing.
