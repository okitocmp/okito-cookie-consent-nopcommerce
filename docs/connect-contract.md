# nopCommerce ↔ Okito connection contract (v1)

How the nopCommerce plugin connects a store to one Okito website and then
manages it from the nopCommerce admin. Both sides follow this file; change it
first, then the code.

The design is OAuth 2.0 authorization code with PKCE (RFC 7636), opened in a
**popup**, not an iframe: a top-level window keeps the normal Okito session,
two-step verification and "Sign in with Google" working, and needs no
third-party cookies.

## 1. Popup: `GET https://app.okito.com/integrations/nopcommerce/connect`

The plugin opens it with `window.open` (about 520×720).

| Query parameter | Rule |
| --- | --- |
| `return_url` | Absolute `https://` URL (or `http://` only when the host is `localhost` / `127.0.0.1`). Its path must end with `/Admin/OkitoCookieConsent/Connected` (case-insensitive). |
| `state` | `^[A-Za-z0-9]{32,128}$`. Returned unchanged. |
| `code_challenge` | `BASE64URL(SHA256(code_verifier))`, 43 characters. |
| `code_challenge_method` | Always `S256`. |
| `site_url` | The store URL (`https://shop.example.com/`). Used to preselect or prefill the website; not trusted for anything else. |
| `store_name` | Optional, up to 100 characters, shown in the consent text. |
| `lang` | Optional two-letter language for the page (`tr`, `en`, …). |

The page:

1. Asks the visitor to sign in or sign up if needed (normal Okito login).
2. Lists the websites the user may manage (owner or admin role on the site).
   The one whose domain matches `site_url` comes first. If none matches, it
   offers to add `site_url`'s domain as a new website (normal plan limits).
3. Shows: "**{store_name}** (nopCommerce at {return_url host}) will be able to
   manage the banner, cookies, scans, script blocking and statistics of
   **{domain}**." with **Allow** and **Cancel**.
4. **Allow** is refused (400 `DOMAIN_MISMATCH`, shown as an error on the page,
   no redirect) unless the `return_url` host is the Okito website's domain or
   a subdomain of it, ignoring a leading `www.` on both sides (a store at
   `shop.a.com` may connect the website `a.com`; `a.com` may not connect
   `shop.a.com`, and `a.com` may not connect `b.com`). A `return_url` on a
   local host (`localhost`, `127.0.0.1`, `[::1]`, or a name ending in
   `.localhost`, `.local` or `.test`) may connect any website, in every
   environment; the page shows a warning for it. This is the same rule as
   the other platforms' connect pages.
5. On **Allow**: redirect the popup to
   `{return_url}?code={code}&state={state}`.
   On **Cancel**: `{return_url}?error=access_denied&state={state}`.
   On a bad request (invalid parameters): show an error page, never redirect.

The code: `{zone}.{32 random bytes, base64url}` (`tr.…` or `eu.…`, so either
zone can forward it), single use, valid 10 minutes, stored hashed, bound to the
user, the website, `return_url` and `code_challenge`. The plugin treats it as
opaque text.

## 2. Exchange: `POST https://app.okito.com/api/integrations/nopcommerce/token`

Server to server (from the nopCommerce server; no cookies, no Origin check).

```json
{ "code": "…", "code_verifier": "…", "redirect_uri": "<the return_url without query>" }
```

`200`:

```json
{
  "accessToken": "okito_site_…",
  "apiBaseUrl": "https://app.okito.com",
  "website": { "id": "uuid", "domain": "shop.example.com", "websiteKey": "eu_okito-12ab34-56cd78-d" },
  "connectionId": "uuid"
}
```

- `apiBaseUrl` is where the plugin sends the API calls of section 3: the
  origin that serves this website (`https://app.okito.com` or
  `https://eu.okito.com`). The plugin accepts only these two.
- Errors: `400 {"error":"invalid_grant"}` for an unknown, used, expired code, a
  wrong `code_verifier`, a different `redirect_uri` or a website that already
  has 20 connections (then with an `error_description`); `400
  {"error":"invalid_request"}` for a malformed body; `429
  {"error":"rate_limited"}`; `503 {"error":"temporarily_unavailable"}`.
  A code is burned by the first exchange attempt, right or wrong.

## 3. The connection key: `okito_site_…`

- Sent as `Authorization: Bearer okito_site_…` from the nopCommerce server
  only. Never in a query string, never in the browser.
- Bound to **one website** and to the user who connected it. Each request
  runs as that user, so the user's site role and the site's plan features
  still decide every action. A path whose website id (`:id`, `:websiteId`,
  `:siteId`, or a `websiteId` query/body value) is not the bound website
  answers `403 {"error":"WEBSITE_SCOPE"}`.
- Allowed operations: the operations of `PANEL_API_ALLOWLIST` that act on
  one website, plus section 4. No DELETE, billing, team, account or agency
  route. `GET /api/websites` is not allowed (use section 4).
- No expiry. Revoked when the store disconnects (section 4), when the user
  revokes it in the dashboard, when the user loses access to the website, or
  when the user's account is deactivated or deleted. A password change does
  **not** revoke it (stores would stop working without anyone noticing).
- Error bodies carry `error`, `code` and `message`. A method or path outside
  the allowlist (every DELETE, `GET /api/websites`): `403 API_KEY_SCOPE`. Too
  many requests: `429 RATE_LIMITED` with `Retry-After` (600 requests and 150
  writes per 15 minutes per key).
- Revoked or unknown key: `401 {"error":"CONNECTION_REVOKED"}`. The plugin
  then shows "Connect again" and keeps printing the banner with the Website
  Key it already has.
- Stored hashed; at most 20 active connections per website.

## 4. Connection routes (bearer = the connection key)

| Route | Answer |
| --- | --- |
| `GET /api/integrations/nopcommerce/connection` | `200 {"connectionId","website":{"id","domain","websiteKey"},"connectedAt","connectedBy":{"name"}}` |
| `POST /api/integrations/nopcommerce/disconnect` | `204`; the key stops working at once. |
| `POST /api/integrations/nopcommerce/launch` `{"origin":"https://store.example"}` | `200 {"url":"{apiBaseUrl}/nopcommerce-app/?launch=…","expiresAt"}` (address valid 2 minutes, session 2 hours); `400 INVALID_ORIGIN` (also for an origin with capitals: the plugin sends it lower-cased); `429`; `503`. |

The launch address opens the Okito dashboard of the connection's one website
(no switching to other websites), as `/umbraco-app/` does for Umbraco: it may
be framed only by the `origin` its launch token names (`frame-ancestors`),
sends no Referer, and when its session ends posts
`{type:"okito:session-expired"}` to `window.parent`. The plugin frames only an
address that starts with `apiBaseUrl + "/nopcommerce-app/"`, with
`referrerpolicy="no-referrer"`, `allow="clipboard-write"` and
`sandbox="allow-scripts allow-same-origin allow-forms allow-popups
allow-popups-to-escape-sandbox allow-downloads"`, and launches again at most
once every 10 seconds.

## 5. Dashboard

- The website's settings list its nopCommerce connections (store host,
  connected at, by whom) with a **Disconnect** button.
- The first connection sets `marketing_config.integration.source =
  'nopcommerce'` when no source is set yet.

## 6. Plugin side


- Creates `state` and `code_verifier` (32 random bytes each, base64url), keeps
  them server-side for 10 minutes for this admin user and store scope, and
  opens the popup with `return_url =
  {store admin URL}/Admin/OkitoCookieConsent/Connected`.
- `Connected` checks `state`, exchanges the code, stores `accessToken`,
  `apiBaseUrl`, `website.id`, `website.domain`, `connectionId` and the Website
  Key (validated with the key rule) in the plugin settings **of the chosen
  store scope**, then tells the opener window (same origin `postMessage`) and
  closes itself.
- `accessToken` is never written into a page, a log or a URL.
- Requests carry `User-Agent: Okito nopCommerce Plugin/{version}` and a
  timeout of 10 seconds.
