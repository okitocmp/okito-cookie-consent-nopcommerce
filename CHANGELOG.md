# Changelog

## 1.0.0

First version, for nopCommerce 5.00 and 4.90.

- Early blocker, Google Consent Mode v2 default (with IAB TCF or GPP stub) and
  the Okito script at the top of `<head>` on public pages, matching the
  WordPress plugin 1.1.8.
- Settings per store: banner on/off, Website Key, early blocker, cookie table
  topic; **Test connection** button.
- **Connect with Okito** (popup, OAuth code with PKCE, a key for one website)
  and an **Okito** page in the admin menu that shows the website's Okito
  dashboard in a frame, as the Umbraco package does. Disconnect, and
  connections ended on uninstall.
- Cookie table on a chosen topic page.
- Warns when nopCommerce's own cookie notice is on or the widget is inactive.
- English and Turkish texts; texts are added to languages created later.
