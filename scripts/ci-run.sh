#!/usr/bin/env bash
# Runs a CI command and re-emits its errors as GitHub annotations, so they are visible on the
# public run page without opening the full log (useful when an AI agent reads CI results).
# Usage: scripts/ci-run.sh <command> [args...]
set -uo pipefail

log="$(mktemp)"
"$@" 2>&1 | tee "$log"
status=${PIPESTATUS[0]}

if [[ $status -ne 0 ]]; then
  # MSBuild / NuGet / test failures: "error XX1234: ...", "Failed TestName", format violations.
  grep -E "error [A-Z]+[0-9]+|: error |^\s*Failed |WHITESPACE|IMPORTS|warning NU" "$log" \
    | sed -E 's/^[[:space:]]+//' \
    | sort -u \
    | head -n 40 \
    | while IFS= read -r line; do
        # Annotation messages must stay on one line; escape % and keep it short.
        msg="${line//%/%25}"
        echo "::error title=$1 failed::${msg:0:900}"
      done
fi

rm -f "$log"
exit "$status"
