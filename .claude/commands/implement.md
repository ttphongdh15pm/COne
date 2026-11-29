---
description: Carry out a whole ticket following the process in CLAUDE.md
argument-hint: CT-xxx
---

Carry out ticket **$ARGUMENTS** exactly as described in "Working on a ticket" in `CLAUDE.md`.

## 1. Prepare
- Open `docs/tickets/$ARGUMENTS-*.md`. If it does not exist, stop and report.
- Read the `spec` sections (in `docs/TECH_SPEC.md`), the `urs` codes (in `docs/URS.md`) and the related ADRs.
- Check `depends_on`: if any ticket is not `done`, **stop**, list them, and ask the user whether to continue.
- `type: Non-tech`: only help write documents; no code, no `status` change.
- `git status` must be clean. Create a branch from the latest `main` following the rules in `CLAUDE.md`: `Features/$ARGUMENTS-<short-slug>` for new features, `Bugfixes/...` for bug fixes, `Improvements/...` for technical, infrastructure, refactoring, CI and documentation work.

## 2. Plan
- Set `status: in-progress`.
- Write under "Implementation notes": files to create/change, the tests for each acceptance criterion, risks.
- Tickets of 8 points or more, or a plan touching more than about 15 files: present the plan and **wait for the user's approval** before coding.
- An ambiguity that affects the business: write it under "Open questions", set `status: blocked`, ask the user, stop.

## 3. Do
- Write tests first from the acceptance criteria and run them to see them fail.
- Write code until they pass. Small commits per sensible step (`feat($ARGUMENTS): ...`, `test($ARGUMENTS): ...`).

## 4. Verify (mandatory, skip nothing)
```bash
dotnet format
dotnet build      # must have 0 warnings
dotnet test       # without Docker: --filter "Category!=Integration", and say so in the PR
```
When `deploy/` changes: also run `docker compose -f deploy/compose.yaml -f deploy/compose.dev.yaml config -q`.

## 5. Review
- Call the `code-reviewer` subagent with the diff against `main`. Fix every Blocker and Major.
- Call the `acceptance-checker` subagent with the ticket code. Every criterion must be `PASS` or have a clear reason.

## 6. Finish
- Tick the criteria met in the ticket; set `status: review`; complete "Implementation notes" (what was done, which decisions, how to check by hand if needed).
- A new technical decision: update `docs/TECH_SPEC.md` or create an ADR with `/adr`.
- Ask the user before `git push` and `gh pr create`. The PR uses the template in `.github/pull_request_template.md`.
- Report back to the user in a few lines: what was done, which tests, what is left.
