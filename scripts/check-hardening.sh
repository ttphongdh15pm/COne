#!/usr/bin/env bash
# CT-111: checks the least-privilege settings of the compose files and, with --running, the started stack:
# container users and capabilities, security headers and TLS versions. Run from the repository root.
set -euo pipefail
cd "$(dirname "$0")/../deploy"
failures=0
fail() { echo "::error::$1"; failures=$((failures + 1)); }

# Every service in every combination of compose files drops all capabilities and forbids privilege gain.
for files in "compose.yaml -f compose.dev.yaml" "compose.yaml -f compose.prod.yaml"; do
  config=$(docker compose -f $files config --format json)
  for service in $(echo "$config" | jq -r '.services | keys[]'); do
    echo "$config" | jq -e --arg s "$service" '.services[$s].cap_drop // [] | index("ALL")' >/dev/null \
      || fail "$service ($files): cap_drop must contain ALL"
    echo "$config" | jq -e --arg s "$service" '.services[$s].security_opt // [] | index("no-new-privileges:true")' >/dev/null \
      || fail "$service ($files): security_opt must contain no-new-privileges:true"
  done
  for service in proxy web api worker; do
    [[ $(echo "$config" | jq -r --arg s "$service" '.services[$s].read_only // false') == "true" ]] \
      || fail "$service ($files): read_only must be true"
  done
done

if [[ "${1:-}" == "--running" ]]; then
  # Services whose images allow it run as a non-root user.
  for service in web api worker cache auth preview; do
    user=$(docker inspect --format '{{.Config.User}}' "$(docker compose -f compose.yaml ps -q "$service")")
    hostUser=$(docker compose -f compose.yaml config --format json | jq -r --arg s "$service" '.services[$s].user // ""')
    effective=${hostUser:-$user}
    [[ -n "$effective" && "$effective" != "0" && "$effective" != "root" && "$effective" != 0:* ]] \
      || fail "$service runs as root (user '$effective')"
  done

  base=https://localhost:${HTTPS_PORT:-8443}

  # Keycloak has no healthcheck in compose (its image has no curl); wait until the realm answers through the proxy.
  for _ in $(seq 1 60); do
    curl -skf -o /dev/null "$base/auth/realms/cone" && break
    sleep 3
  done
  check_headers() {
    local path=$1 expected_csp=$2
    local headers
    headers=$(curl -sk -o /dev/null -D - "$base$path" | tr -d '\r' | tr '[:upper:]' '[:lower:]')
    for header in "strict-transport-security: max-age=31536000" "x-content-type-options: nosniff" \
                  "referrer-policy: strict-origin-when-cross-origin" "permissions-policy: camera=()"; do
      grep -q "^$header" <<<"$headers" || fail "$path: missing '$header'"
    done
    grep -q "^content-security-policy:.*$expected_csp" <<<"$headers" || fail "$path: Content-Security-Policy without \"$expected_csp\""
    if grep -q "^server:" <<<"$headers"; then fail "$path: the Server header is still sent"; fi
  }
  check_headers / "frame-ancestors 'none'"
  check_headers /health/live "default-src 'none'"
  check_headers /cone-uploads/missing "default-src 'none'"
  check_headers /auth/realms/cone "frame-ancestors"
  check_headers /no-such-page-or-error "frame-ancestors"

  # The web app's policy allows scripts only from COne itself.
  csp=$(curl -sk -o /dev/null -D - "$base/" | tr -d '\r' | grep -i '^content-security-policy:' || true)
  grep -q "script-src 'self';" <<<"$csp" || fail "web: script-src must be 'self' only"

  # TLS 1.2 and 1.3 are accepted, 1.1 is not.
  curl -sk --tlsv1.2 --tls-max 1.2 -o /dev/null "$base/health/live" || fail "TLS 1.2 is refused"
  curl -sk --tlsv1.3 -o /dev/null "$base/health/live" || fail "TLS 1.3 is refused"
  if openssl s_client -connect "localhost:${HTTPS_PORT:-8443}" -tls1_1 </dev/null >/dev/null 2>&1; then
    fail "TLS 1.1 is accepted"
  fi
fi

if (( failures > 0 )); then
  echo "$failures hardening check(s) failed"
  exit 1
fi
echo "hardening checks passed"
