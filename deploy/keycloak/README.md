# Keycloak

`import/cone-realm.json` is imported at startup (`--import-realm`) when the realm does not exist yet.
Placeholders such as `${CONE_SITE_URL}` and `${CONE_WEB_CLIENT_SECRET}` are replaced from the container environment.

- Clients: `cone-web` (confidential, PKCE), `cone-desktop` (public, PKCE, loopback redirect), `cone-api` (audience only).
- Access tokens live 15 minutes; sessions end after 8 hours idle; refresh tokens are single-use.
- Accounts are local to Keycloak (decision 2026-11-28: no AD/LDAP). Self-registration is off; an admin creates users.
- Password policy: at least 12 characters, not the username or email, not one of the last 3 passwords.
- Brute-force protection locks an account after 10 failed attempts.
- "Forgot password" emails need SMTP configured in the realm (Realm settings > Email).
- Which email domains may use COne is enforced by the Api (`Authentication__AllowedEmailDomains__0=tma.com.vn`).

Changing this file does not update an existing realm: change it in the admin console too, or export the realm again.
