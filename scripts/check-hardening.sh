#!/usr/bin/env bash
# CT-111: checks the least-privilege settings of the compose files and, with --running, the started stack:
# container users, security headers and TLS versions. Run from the repository root.
set -euo pipefail
cd "$(dirname "$0")/../deploy"
failures=0
fail() { echo "::error::$1"; failures=$((failures + 1)); }

# Capabilities a service may add back. Anything else, or a new service with capabilities, needs a review and a line here.
declare -A allowed_caps=(
  [proxy]="NET_BIND_SERVICE"
  [antivirus]="CHOWN DAC_OVERRIDE FOWNER SETGID SETUID"
)

# Every service in every combination of compose files drops all capabilities, forbids privilege gain and has none of
# the settings that undo container isolation.
for files in "compose.yaml -f compose.dev.yaml" "compose.yaml -f compose.prod.yaml"; do
  config=$(docker compose -f $files config --format json)
  for service in $(echo "$config" | jq -r '.services | keys[]'); do
    svc=$(echo "$config" | jq --arg s "$service" '.services[$s]')
    jq -e '.cap_drop // [] | index("ALL")' <<<"$svc" >/dev/null \
      || fail "$service ($files): cap_drop must contain ALL"
    jq -e '.security_opt // [] | index("no-new-privileges:true")' <<<"$svc" >/dev/null \
      || fail "$service ($files): security_opt must contain no-new-privileges:true"
    [[ $(jq -r '.privileged // false' <<<"$svc") == "false" ]] || fail "$service ($files): privileged is not allowed"
    jq -e '.security_opt // [] | map(select(test("unconfined"))) | length == 0' <<<"$svc" >/dev/null \
      || fail "$service ($files): seccomp/apparmor must not be unconfined"
    for mode in pid ipc network_mode userns_mode; do
      [[ $(jq -r --arg m "$mode" '.[$m] // ""' <<<"$svc") != host ]] || fail "$service ($files): $mode: host is not allowed"
    done
    jq -e '[.volumes // [] | .[] | .source // ""] | map(select(test("docker\\.sock|podman\\.sock"))) | length == 0' <<<"$svc" >/dev/null \
      || fail "$service ($files): the container engine socket must not be mounted"
    allowed=" ${allowed_caps[$service]:-} "
    for cap in $(jq -r '.cap_add // [] | .[]' <<<"$svc"); do
      [[ "$allowed" == *" $cap "* ]] || fail "$service ($files): cap_add $cap is not in the allow-list of scripts/check-hardening.sh"
    done
  done
  for service in proxy web api worker cache; do
    [[ $(echo "$config" | jq -r --arg s "$service" '.services[$s].read_only // false') == "true" ]] \
      || fail "$service ($files): read_only must be true"
  done
done

# SeaweedFS's master, volume and filer ports check no credentials: the store must not share a network with web,
# auth or antivirus (only the backend and the proxy reach it). Development publishes a port and is exempt.
config=$(docker compose -f compose.yaml -f compose.prod.yaml config --format json)
jq -e '.services.objectstore.networks | has("edge") | not' <<<"$config" >/dev/null \
  || fail "objectstore must not be on the edge network"

if [[ "${1:-}" == "--running" ]]; then
  # Every running service uses a non-root user, except these, which stay root inside the container without
  # capabilities (except the allow-list above); the reasons are next to each service in compose.yaml and in TS-16.
  root_allowed=" proxy objectstore search antivirus "
  for service in $(docker compose -f compose.yaml ps --services); do
    [[ "$root_allowed" == *" $service "* ]] && continue
    user=$(docker inspect --format '{{.Config.User}}' "$(docker compose -f compose.yaml ps -q "$service")")
    [[ -n "$user" && "$user" != "0" && "$user" != 0:* && "$user" != "root" && "$user" != root:* ]] \
      || fail "$service runs as root (user '$user')"
  done

  base=https://localhost:${HTTPS_PORT:-8443}

  # Keycloak has no healthcheck in compose (its image has no curl); wait until the realm answers through the proxy.
  ready=false
  for _ in $(seq 1 60); do
    if curl -skf -o /dev/null "$base/auth/realms/cone"; then ready=true; break; fi
    sleep 3
  done
  $ready || fail "Keycloak did not answer through the proxy within 180 s"

  # Checks one route: the status code proves the answer came from the route's upstream and not from Caddy's error
  # handler, and the policy fragment is one that only that route's Content-Security-Policy contains.
  check_route() {
    local path=$1 expected_status=$2 expected_csp=$3
    local response headers status
    response=$(curl -sk -o /dev/null -D - "$base$path" | tr -d '\r')
    headers=$(tr '[:upper:]' '[:lower:]' <<<"$response")
    status=$(head -n1 <<<"$response" | awk '{print $2}')
    [[ "$status" =~ ^($expected_status)$ ]] || fail "$path: status $status, expected $expected_status"
    for header in "strict-transport-security: max-age=31536000" "x-content-type-options: nosniff" \
                  "referrer-policy: strict-origin-when-cross-origin" "permissions-policy: camera=()" \
                  "cross-origin-opener-policy: same-origin"; do
      grep -q "^$header" <<<"$headers" || fail "$path: missing '$header'"
    done
    grep -qF "$expected_csp" <<<"$(grep '^content-security-policy:' <<<"$headers")" \
      || fail "$path: Content-Security-Policy without \"$expected_csp\""
    if grep -q "^server:" <<<"$headers"; then fail "$path: the Server header is still sent"; fi
  }
  # The web app answers / with a redirect to sign in.
  check_route / 302 "script-src 'self';"
  check_route /health/live 200 "default-src 'none'; frame-ancestors 'none'"
  # SeaweedFS answers an unsigned request itself (403 or 404, never Caddy's 502); the policy is the storage one.
  check_route /cone-uploads/missing "403|404" "img-src 'self' data:; media-src 'self'"
  check_route /auth/realms/cone 200 "frame-ancestors"

  # An error Caddy answers itself (file_server 404) goes through handle_errors and keeps the headers.
  check_route /updates/does-not-exist 404 "default-src 'none'; frame-ancestors 'none'"
  body=$(curl -sk "$base/updates/does-not-exist")
  [[ "$body" == "404 Not Found" ]] || fail "/updates/does-not-exist: body '$body' does not come from handle_errors"

  # TLS 1.2 and 1.3 are accepted, 1.1 is not. The client allows TLS 1.1 explicitly (SECLEVEL=0), so a refusal can only
  # come from the server, which answers with a protocol version alert.
  curl -sk --tlsv1.2 --tls-max 1.2 -o /dev/null "$base/health/live" || fail "TLS 1.2 is refused"
  curl -sk --tlsv1.3 -o /dev/null "$base/health/live" || fail "TLS 1.3 is refused"
  tls11=$(openssl s_client -connect "localhost:${HTTPS_PORT:-8443}" -tls1_1 -cipher 'DEFAULT:@SECLEVEL=0' </dev/null 2>&1 || true)
  # s_client prints the session block even when the handshake failed; a finished handshake names a real cipher.
  if grep -E "^New, .*Cipher is " <<<"$tls11" | grep -qv "(NONE)"; then
    fail "TLS 1.1 is accepted: $(grep -E '^New, |Protocol' <<<"$tls11" | tr '\n' ' ')"
  elif ! grep -qi "alert protocol version" <<<"$tls11"; then
    fail "TLS 1.1 check inconclusive (the server sent no protocol version alert): $(tail -n 3 <<<"$tls11" | tr '\n' ' ')"
  fi
fi

if (( failures > 0 )); then
  echo "$failures hardening check(s) failed"
  exit 1
fi
echo "hardening checks passed"
