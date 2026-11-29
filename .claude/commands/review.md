---
description: Review the current branch against main with the code-reviewer subagent
---

1. Run `git diff main...HEAD --stat` and `git log main..HEAD --oneline` to see the scope.
2. Take the ticket code from the branch name (`Features/CT-xxx-...`, `Bugfixes/CT-xxx-...`, `Improvements/CT-xxx-...`) and open that ticket file. If the branch name breaks the rules, report it as Minor.
3. Call the `code-reviewer` subagent with the ticket code and the diff scope.
4. Present the result by severity Blocker / Major / Minor, each with `file:line` and a fix. **Do not fix anything yourself** unless the user asks.
