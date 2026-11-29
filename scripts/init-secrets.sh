#!/usr/bin/env bash
# Creates local secrets for the compose stack. Safe to re-run: existing files are kept.
set -euo pipefail
cd "$(dirname "$0")/../deploy"
mkdir -p secrets

rand() { head -c 32 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c "${1:-32}"; }

if [[ ! -f secrets/db_password ]]; then
  rand 32 > secrets/db_password
  echo "created deploy/secrets/db_password"
fi

if [[ ! -f secrets/cache_password ]]; then
  rand 32 > secrets/cache_password
  echo "created deploy/secrets/cache_password"
fi

if [[ ! -f secrets/seaweedfs_s3.json ]]; then
  cat > secrets/seaweedfs_s3.json <<JSON
{
  "identities": [
    {
      "name": "cone",
      "credentials": [{ "accessKey": "$(rand 20)", "secretKey": "$(rand 40)" }],
      "actions": ["Admin", "Read", "Write", "List", "Tagging"]
    }
  ]
}
JSON
  echo "created deploy/secrets/seaweedfs_s3.json"
fi

if [[ ! -f .env ]]; then
  sed -e "s/^KEYCLOAK_ADMIN_PASSWORD=.*/KEYCLOAK_ADMIN_PASSWORD=$(rand 24)/" \
      -e "s/^KEYCLOAK_DB_PASSWORD=.*/KEYCLOAK_DB_PASSWORD=$(rand 24)/" \
      -e "s/^MEILI_MASTER_KEY=.*/MEILI_MASTER_KEY=$(rand 32)/" \
      -e "s/^CONE_WEB_CLIENT_SECRET=.*/CONE_WEB_CLIENT_SECRET=$(rand 40)/" \
      .env.example > .env
  echo "created deploy/.env"
fi
