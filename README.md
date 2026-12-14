# Okito Cookie Consent for nopCommerce

A nopCommerce widget plugin that adds the [Okito](https://okito.com) cookie
consent banner to a store. It prints the same head block as the Okito
WordPress plugin 1.1.8: the early blocker, the Google Consent Mode v2 default
(with the IAB TCF or GPP stub when the banner needs one) and the Okito script.

- System name: `Widgets.OkitoCookieConsent`
- Supported: nopCommerce **5.00** (.NET 10) and **4.90** (.NET 9). One zip holds
  a build for each; nopCommerce picks the right one through `uploadedItems.json`.
- Texts: English and Turkish (locale resources).

## Install (store owner)

1. Admin area → **Configuration → Local plugins → Upload plugin or theme**, choose
   `okito-cookie-consent-nopcommerce-<version>.zip`.
2. Restart the application if the plugin is not listed yet, then click
   **Install** next to *Okito Cookie Consent* and **Restart application to apply
   changes**.
3. Click **Configure**, then **Connect with Okito**. In the window that opens,
   sign in (or create a free account), choose the store's website and click
   **Allow**. The Website Key is filled in and the banner is turned on.
   - By hand instead: open *Set it up by hand with a Website Key*, paste the
     key from [app.okito.com](https://app.okito.com), click **Test connection**,
     tick **Show the cookie banner** and save. The banner works the same; only
     the Okito page below needs the connection.
4. Turn off **Display EU cookie law warning** (Configuration → Settings → General
   settings) once the banner runs. The plugin warns about it but never turns it
   off for you.

### Settings

| Setting | Default | Notes |
| --- | --- | --- |
| Show the cookie banner | off | Nothing is printed until it is on and a valid key is saved. |
| Website Key | empty | Trimmed and checked with the same rule as the Okito server (`isValidWebsiteKey`). An invalid key is never saved and never printed. |
| Early blocker | on | Same default as WordPress 1.1.6+. |
| Cookie table on page | none | A topic (Content management → Topics) that shows the cookie table below its text. |

All of them can be overridden per store with the usual store scope selector:
a Website Key works only on the domain it was created for, so stores on other
domains need their own key.

### The Okito page in the nopCommerce admin

Once connected, **Okito** in the admin menu (and **Open Okito** on the plugin
page) shows the Okito dashboard of the store's website inside the
nopCommerce admin, as the Umbraco package does: banner design, cookies,
script blocking, consent records and reports, all of it.

The page asks this nopCommerce server for a short-lived address of the
dashboard. The server gets it from Okito with the connection key and the
admin's own origin; Okito lets only that origin show the page in a frame. The
connection key never reaches the browser. When the dashboard's session ends,
the page opens a new one by itself. If the connection was removed in Okito,
the page says so and links to the settings; if Okito cannot be reached, it
offers **Try again**.

The plugin page is laid out like the Umbraco package's: **Okito account**
(connect, open Okito, disconnect), the status warnings and **Settings** on the
left, **Setup** steps on the right.

**How the connection works** ([docs/connect-contract.md](docs/connect-contract.md)):
OAuth authorization code with PKCE in a popup (not an iframe, so the normal
Okito sign-in, two-step verification and "Sign in with Google" work and no
third-party cookies are needed). The attempt travels in an encrypted,
10-minute cookie (ASP.NET Core data protection), so it works on web farms
that share their data protection keys. The plugin exchanges the one-time code
server to server for an `okito_site_` key that works for that one website
only. The key is stored in the plugin settings, sent only to `app.okito.com` /
`eu.okito.com`, never written into a page, and the HTTP client does not follow
redirects with it. Admins who can see *All settings* can see it there, as
with other plugins' API keys.

**Disconnect** ends the key in Okito and removes it here; the banner keeps
running with its Website Key. Uninstalling the plugin ends all its
connections. A store scope can have its own connection; a store without one
uses the connection of *all stores*, and its **Disconnect** is hidden so it
cannot end the others' connection.

### Cookie table

The WordPress shortcode `[okito_cookie_table]` prints
`<div class="okito-cookie-table" data-okito-cookie-table></div>`, which the Okito
script fills. Here the merchant picks the cookie policy topic in the settings
and the plugin adds the same element in the `topic_details_bottom` widget zone.
To place it elsewhere in the text, paste that line into the topic's HTML; the
plugin then does not add a second one.

## What is printed, and where

On every public page (never in the admin area, never on the install page):

```html
<script id="okito-early-blocker" data-cfasync="false">/* the blocker from Okito */</script>
<script data-cfasync="false">/* TCF or GPP stub, Consent Mode default, stored choice */</script>
<script id="okito" src="https://cdn.okito.com/js/KEY" async fetchpriority="high" data-cfasync="false"></script>
```

The text of the second block is a copy of the WordPress 1.1.8 block (only the
marker `src: 'nopcommerce'` differs). Okito's own unit tests compare the two
and fail when they drift apart.

**Position.** The plugin handles nopCommerce's `PageRenderingEvent` and puts the
block first among the head parts, so it comes right after the title and meta
tags: before the SEO *custom head tags*, the theme's head, CSS, the
`head_html_tag` widget zone (Google Analytics, Facebook Pixel), head scripts and
*header custom HTML*. A theme with its own `_Root.Head.cshtml` that does not
publish the event gets the block from the `head_html_tag` zone instead; the
plugin's display order (-100) puts it ahead of the other widgets there.

Still possible to come first: a theme that writes scripts above the head
parts, or another plugin whose `PageRenderingEvent` handler runs after ours and
also inserts at the top.

**Caching, bundling, CSP.** nopCommerce has no output cache. Bundling only
touches files registered through `NopHtml`, not this block. *HTML minification*
(off by default) minifies the inline scripts; the store tests turn it on and
check that the scripts stay complete, in order and valid. The default
`web.config` CSP allows inline scripts and any script host; a stricter CSP must
allow `cdn.okito.com` and inline scripts.

## Requests to Okito (external services)

The store server calls `https://cdn.okito.com` with `IHttpClientFactory`
(10 s timeout, header `User-Agent: Okito nopCommerce Plugin/<version>`, no
cookies, no visitor data):

| Request | When | Cached |
| --- | --- | --- |
| `GET /api/embed/KEY/tcf-stub` | site settings (stubs, Consent Mode regions) | 1 hour; 5 minutes when Okito says the answer is temporary or the request failed |
| `GET /js/KEY/blocker.js?v=<hour>` | inline early blocker copy | 12 hours; 10 minutes after a failure |
| `GET /js/KEY?healthcheck=1` | **Test connection** only | not cached |

When the store is connected, **Connect**, **Disconnect** and the Okito page
also call `https://app.okito.com` (or `eu.okito.com` for EU websites) with
the connection key: only when an admin uses them, never for a store visitor.
The Okito page itself is then loaded by the admin's browser from that
origin. The routes are listed in
[docs/connect-contract.md](docs/connect-contract.md).

Pages never wait for Okito. Answers are refreshed in the background, one
request at a time, and the last good ones are kept in
`App_Data/OkitoCookieConsent` so they survive restarts. Until a first answer
exists the page gets the built-in default (TCF stub, EEA/UK/CH denied) and the
blocker as a normal `<script src>`. Saving the settings waits at most 3 seconds
for a first answer so the next page is already complete.

The visitor's browser loads the Okito script from `cdn.okito.com`, which shows
the banner and records consent.

## Known limits

- **Preloaded tracker files.** The WordPress plugin also rewrites known tracker
  `<script src>` tags on the server. This plugin does not, so the browser's
  preload scanner may still download such a file early; the early blocker stops
  it from running.
- **No answer and CDN down.** Without any stored blocker copy, the fallback
  `<script src=".../blocker.js">` is synchronous; if the CDN is unreachable for
  the visitor it can delay rendering (same as WordPress).
- **Facebook Pixel plugin.** Its option *Disable for users not accepting Cookie
  Consent* follows nopCommerce's own cookie notice. With that notice turned off
  the option stops the pixel completely; leave it off and let Okito's early
  blocker hold the pixel instead.
- **Server-side tracking** (Facebook Conversions API, GA4 Measurement Protocol)
  runs on the server and is not governed by the banner.

## Build

Needs the .NET 9 and 10 SDKs and the nopCommerce sources (official repository,
outside this repository):

```powershell
git clone --depth 1 --branch release-5.00.2 https://github.com/nopSolutions/nopCommerce C:\tmp\okito-nopcommerce\src\nop-5.00.2
git clone --depth 1 --branch release-4.90.8 https://github.com/nopSolutions/nopCommerce C:\tmp\okito-nopcommerce\src\nop-4.90.8
dotnet build C:\tmp\okito-nopcommerce\src\nop-5.00.2\src\Presentation\Nop.Web\Nop.Web.csproj -c Release
dotnet build C:\tmp\okito-nopcommerce\src\nop-4.90.8\src\Presentation\Nop.Web\Nop.Web.csproj -c Release
.\build.ps1
```

The zip lands in `artifacts/` (git-ignored). Keep `Version` in `src/plugin.json`
and the project file the same; the build checks it.

## Tests

The unit tests (key rule, head output against WordPress and the dashboard,
malformed answers, cache and failure behaviour, locales) compare the plugin
with other parts of Okito, so they run in Okito's own repository.

Store tests: install real nopCommerce stores in Docker (PostgreSQL, containers
and networks named `okito-nop-*`, ports 18500/18501 and 18191, or `OKITO_STUB_PORT`), upload the zip
and check the pages against a local stub of the Okito CDN. Needs Docker,
Node.js 20+ and a built zip. Each store is removed after a passing run.

```powershell
node tests/store/test.mjs                 # 5.00.2 and 4.90.8
node tests/store/test.mjs --keep 5.00.2   # leave the store running to look at
node tests/store/stub-cdn.mjs             # the stub on its own, port 18191
```

Set `OKITO_STUB_BLOCKER` to a saved copy of the real `blocker.js` to test HTML
minification with it. The store reads the stub through the configuration value
`Okito:CdnBaseUrl` (environment `Okito__CdnBaseUrl`); stores never set it.

To remove a store left running: `docker rm -f -v okito-nop-web-5.00.2 okito-nop-db-5.00.2`
and `docker network rm okito-nop-net-5.00.2`.

## License

MIT. See [LICENSE](LICENSE).
