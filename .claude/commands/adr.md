---
description: Create a new ADR for a technical decision
argument-hint: <decision title>
---

Create an Architecture Decision Record for: **$ARGUMENTS**

1. Find the highest number in `docs/adr/NNNN-*.md` and use the next one (4 digits).
2. Copy the structure of `docs/adr/0000-template.md`. File name: `NNNN-<english-slug>.md`.
3. Write in English: context (cite `TS-x`, `NFR-x`, tickets), at least 2 options with pros and cons, the decision, consequences.
4. Status `Proposed`. Change it to `Accepted` only when the user agrees.
5. If the decision changes `docs/TECH_SPEC.md`: update the related section and add a line "See ADR-NNNN".
6. When an ADR replaces an older one: set the old ADR's status to `Superseded by ADR-NNNN`.
