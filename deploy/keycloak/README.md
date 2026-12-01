# Keycloak

`import/cone-realm.json` is imported at startup (`--import-realm`) when the realm does not exist yet.
Placeholders such as `${CONE_SITE_URL}` and `${CONE_WEB_CLIENT_SECRET}` are replaced from the container environment.

- Clients: `cone-web` (confidential, PKCE), `cone-desktop` (public, PKCE, loopback redirect), `cone-api` (audience only),
  `cone-api-admin` (CT-013: client credentials only; its service account holds `realm-management` roles `view-users`,
  `query-users`, `manage-users` and `view-realm`, so the Api can list accounts, lock them, end their sessions and grant
  `cone-admin`). Secret `CONE_API_ADMIN_CLIENT_SECRET` in `deploy/.env`.
- Access tokens live 15 minutes; sessions end after 8 hours idle; refresh tokens are single-use.
- Accounts are local to Keycloak (decision 2026-11-28: no AD/LDAP). Self-registration is off; an admin creates users.
- Password policy: at least 12 characters, not the username or email, not one of the last 3 passwords.
- Brute-force protection locks an account after 10 failed attempts.
- "Forgot password" emails need SMTP configured in the realm (Realm settings > Email).
- Which email domains may use COne is enforced by the Api (`Authentication__AllowedEmailDomains__0=tma.com.vn`).

Changing this file does not update an existing realm: change it in the admin console too, or export the realm again.

**Existing realm, `cone-api-admin` missing (created before CT-013).** Run `scripts/init-secrets.sh` (or `.ps1`) to add
`CONE_API_ADMIN_CLIENT_SECRET` to `deploy/.env`, then in the admin console (realm `cone`):

1. Clients > Create client: Client ID `cone-api-admin`, Client authentication on, only "Service accounts roles" ticked.
2. Credentials tab: copy the client secret Keycloak generated into `CONE_API_ADMIN_CLIENT_SECRET` in `deploy/.env` (the
   console cannot set a chosen value; `kcadm.sh update clients/<client uuid> -r cone -s secret=<value>` can).
3. Service accounts roles tab > Assign role > Filter by clients: `realm-management` `view-users`, `query-users`,
   `manage-users`, `view-realm`. `manage-users` lets whoever holds the secret change any account: keep the secret out of
   shared places like any other.
4. `docker compose up -d api` so the Api reads the secret.
