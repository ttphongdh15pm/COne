# Keycloak

`import/cone-realm.json` is imported at startup (`--import-realm`) when the realm does not exist yet.
Placeholders such as `${CONE_SITE_URL}` and `${CONE_WEB_CLIENT_SECRET}` are replaced from the container environment.

- Clients: `cone-web` (confidential, PKCE), `cone-desktop` (public, PKCE, loopback redirect), `cone-api` (audience only).
- Access tokens live 15 minutes; sessions end after 8 hours idle; refresh tokens are single-use.
- Self-registration is off. Users are created by an admin in Keycloak, or come from AD/LDAP once user federation is set up
  (Admin console > User federation > Add LDAP provider). See docs/TECH_SPEC.md TS-6.1.
- Which email domains may use COne is enforced by the Api (`Authentication__AllowedEmailDomains__0=tma.com.vn`).

Changing this file does not update an existing realm: change it in the admin console too, or export the realm again.
