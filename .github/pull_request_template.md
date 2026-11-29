## Ticket

CT-xxx · <title> — `docs/tickets/CT-xxx-....md`

## Done

-

## Acceptance criteria

| # | Criterion | Result | Evidence |
| --- | --- | --- | --- |
| 1 | | PASS / MANUAL | test or manual steps |

## Technical decisions

None / Updated `TECH_SPEC.md` section TS-x / ADR-NNNN

## Checks

- [ ] `dotnet format --verify-no-changes`
- [ ] `dotnet build` without warnings
- [ ] `dotnet test` (say so if Integration tests were skipped)
- [ ] `compose config -q` (if `deploy/` changed)
- [ ] `code-reviewer` subagent: APPROVE
- [ ] `acceptance-checker` subagent: every criterion PASS, or MANUAL with a reason
- [ ] No cloud services added, no secrets committed
- [ ] Ticket updated with `status: review` and "Implementation notes"
