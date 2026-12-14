// Tests the packed plugin in real nopCommerce stores: installs nopCommerce,
// uploads the zip, configures the plugin and reads the pages. See README.md.
//
//   node test.mjs [--keep] [version ...]     default: 5.00.2 4.90.8
//
// --keep leaves the last store installed and running, to look at in a browser
// (start stub-cdn.mjs next to it).
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { startStubCdn } from './stub-cdn.mjs';
import { Store, docker, removeStore, sleep } from './store.mjs';

const CDN_PORT = Number(process.env.OKITO_STUB_PORT ?? 18191);
// How the store reaches the stub; to open the Okito page in a browser on this
// computer, give an address both can reach (e.g. this computer's LAN address).
const STUB_HOST = process.env.OKITO_STUB_HOST ?? 'host.docker.internal';
const PLUGIN = 'Widgets.OkitoCookieConsent';
const CONFIGURE = '/Admin/OkitoCookieConsent/Configure';
const TEST_CONNECTION = '/Admin/OkitoCookieConsent/TestConnection';
const ACTIVE_WIDGETS = 'widgetsettings.activewidgetsystemnames';
const MINIFICATION = 'commonsettings.enablehtmlminification';
const KEY_A = 'okito-aaaaaa-111111-d';
const KEY_B = 'okito-bbbbbb-222222-d';

const keep = process.argv.includes('--keep');
const versions = process.argv.slice(2).filter((arg) => !arg.startsWith('--'));
if (!versions.length) versions.push('5.00.2', '4.90.8');

const artifacts = fileURLToPath(new URL('../../artifacts/', import.meta.url));
const zipName = readdirSync(artifacts).filter((name) => name.endsWith('.zip')).sort().at(-1);
const zip = readFileSync(artifacts + zipName);

const head = (html) => html.slice(0, html.indexOf('</head>'));
const scripts = (html) => [...head(html).matchAll(/<script\b[^>]*>[\s\S]*?<\/script>/g)].map((match) => match[0]);
const hasOkito = (html) => /id="?okito|__okitoInlineConsent/i.test(html) || html.includes(`${STUB_HOST}:`);
const hasKey = (html, key) => new RegExp(`/js/${key}["\\s]`).test(html);
const count = (html, part) => html.split(part).length - 1;

async function run(version, port) {
  const { state: cdn, close } = await startStubCdn(CDN_PORT, `http://${STUB_HOST}:${CDN_PORT}`);
  const store = new Store(version, port, `http://${STUB_HOST}:${CDN_PORT}`);
  const guest = store.guest();
  const front = async () => (await guest.get('/')).text;
  const configurePage = async () => (await store.get(CONFIGURE)).text;
  const configure = (fields) => store.post(CONFIGURE, { Enabled: 'true', WebsiteKey: KEY_A, EarlyBlocker: 'true', CookieTableTopicId: '0', ...fields });
  let passed = 0;
  const check = async (name, test) => {
    await test();
    passed++;
    console.log(`  ok  ${name}`);
  };

  try {
    console.log(`nopCommerce ${version}`);
    store.create();
    await store.install();
    await store.login();

    await store.uploadPlugin(zipName, zip);
    await check('uploaded but not installed: nothing in the store', async () => assert.ok(!hasOkito(await front())));

    await store.changePlugin('install', PLUGIN);
    await check('installed: off, so nothing in the store; listed as active widget', async () => {
      assert.ok(!hasOkito(await front()));
      assert.equal(cdn.log.length, 0);
      assert.ok(store.setting(ACTIVE_WIDGETS).split(',').includes(PLUGIN));
    });

    await check('admin page: opens, in English, without the Okito script', async () => {
      const { status, text } = await store.get(CONFIGURE);
      assert.equal(status, 200);
      assert.match(text, /Test connection/);
      assert.match(text, /https:\/\/app\.okito\.com/);
      assert.ok(!/>\s*Plugins\.Widgets\.OkitoCookieConsent/i.test(text), 'a text is missing');
      assert.ok(!hasOkito(head(text)));
    });

    await check('admin page: closed to guests; a post without a token is refused', async () => {
      assert.ok(!/Test connection/.test((await guest.get(CONFIGURE)).text));
      const noToken = await store.request(TEST_CONNECTION, { method: 'POST', body: new URLSearchParams({ websiteKey: KEY_A }) });
      assert.equal(noToken.status, 400);
      const anonymous = await guest.post(TEST_CONNECTION, { websiteKey: KEY_A }, { page: '/login' });
      assert.notEqual(anonymous.status, 200);
      assert.equal(cdn.log.length, 0);
    });

    await check('connection test: good, unknown, malformed and empty key, Okito down', async () => {
      const token = await store.token(CONFIGURE);
      const test = async (websiteKey) => (await store.post(TEST_CONNECTION, { websiteKey }, { token })).json();
      const results = { good: await test(`  ${KEY_A}\n`), unknown: await test('okito-cccccc-333333-d') };
      const before = cdn.log.length;
      results.malformed = await test('"><script>alert(1)</script>');
      results.empty = await test(' ');
      assert.equal(cdn.log.length, before, 'a malformed key must not be sent');
      cdn.mode = 'down';
      results.down = await test(KEY_A);
      cdn.mode = 'ok';
      for (const [name, result] of Object.entries(results)) console.log(`        ${name}: ${JSON.stringify(result)}`);
      assert.deepEqual(Object.values(results).map((result) => result.success), [true, false, false, false, false]);
      assert.equal(new Set([results.good, results.unknown, results.malformed, results.down].map((result) => result.message)).size, 4);
    });

    await check('invalid key: error shown, nothing saved', async () => {
      const response = await configure({ WebsiteKey: 'okito"><script>alert(1)</script>' });
      const html = await response.text();
      assert.equal(response.status, 200);
      assert.match(html, /field-validation-error/);
      assert.ok(!html.includes('<script>alert(1)'));
      assert.notEqual(store.setting('okitosettings.enabled'), 'True');
      assert.ok(!hasOkito(await front()));
    });

    await check('invalid key written straight to the database: never printed', async () => {
      await store.setSetting('okitosettings.enabled', 'True');
      await store.setSetting('okitosettings.websitekey', `${KEY_A}" onload="alert(1)`);
      const html = await front();
      assert.ok(!hasOkito(html) && !html.includes('alert(1)'));
    });

    // The scripts a real store has in the head.
    await store.setSetting('seosettings.customheadtags', '<script>/*custom-head-tag*/</script>');
    await store.setSetting('commonsettings.headercustomhtml', '<script>/*header-custom-html*/</script>');
    await store.changePlugin('install', 'Widgets.GoogleAnalytics');
    const widgets = store.setting(ACTIVE_WIDGETS);
    if (!widgets.includes('Widgets.GoogleAnalytics')) await store.setSetting(ACTIVE_WIDGETS, `Widgets.GoogleAnalytics,${widgets}`);

    await check('saved: the very first page has everything, first in the head', async () => {
      cdn.log.length = 0;
      assert.equal((await configure({ WebsiteKey: ` ${KEY_A} ` })).status, 302);
      const html = await front();
      const order = scripts(html);
      console.log(order.slice(0, 7).map((script) => `        ${script.replace(/\s+/g, ' ').slice(0, 120)}`).join('\n'));
      assert.match(order[0], /^<script id="okito-early-blocker"[^>]*>\s*\/\* Okito early blocker \*\//);
      assert.match(order[1], /__tcfapi[\s\S]*src: 'nopcommerce'/);
      assert.match(order[2], new RegExp(`^<script id="okito" src="[^"]+/js/${KEY_A}" async fetchpriority="high"`));
      assert.match(order[3], /custom-head-tag/);
      assert.ok(order.findIndex((script) => script.includes('googletagmanager')) > 3, 'Google Analytics comes later');
      assert.ok(order.findIndex((script) => script.includes('header-custom-html')) > 3);
      assert.equal(count(html, 'id="okito"'), 1);
    });

    await check('requests to Okito: one per answer, nothing personal in the headers', async () => {
      await Promise.all(Array.from({ length: 30 }, front));
      console.log(cdn.log.map((entry) => `        ${entry.path} ${JSON.stringify(entry.headers)}`).join('\n'));
      assert.equal(cdn.log.filter((entry) => entry.path.includes('tcf-stub')).length, 1);
      assert.equal(cdn.log.filter((entry) => entry.path.includes('blocker.js')).length, 1);
      for (const { headers } of cdn.log) assert.ok(!headers.cookie && !headers.referer && !headers['x-forwarded-for']);
    });

    await check('other public pages have it, admin pages do not', async () => {
      for (const path of ['/login', '/register', '/cart', '/contactus', '/search', '/page-that-does-not-exist']) {
        assert.ok(scripts((await guest.get(path)).text)[0]?.includes('okito-early-blocker'), path);
      }
      for (const path of ['/Admin', CONFIGURE, '/Admin/Plugin/List', '/Admin/Setting/GeneralCommon', `/Admin/Plugin/EditPopup?systemName=${PLUGIN}`]) {
        const { status, text } = await store.get(path);
        assert.equal(status, 200, path);
        assert.ok(!scripts(text).some((script) => /id="?okito/.test(script)), path);
      }
    });

    await check('HTML minification on: same order, still complete', async () => {
      store.sql(`UPDATE "Setting" SET "Value"='True' WHERE lower("Name")='${MINIFICATION}'`);
      await store.restart();
      const html = await front();
      const order = scripts(html);
      console.log(order.slice(0, 3).map((script) => `        ${script.replace(/\s+/g, ' ').slice(0, 120)}`).join('\n'));
      assert.match(order[0], /id="?okito-early-blocker/);
      assert.match(order[1], /__tcfapi[\s\S]*nopcommerce/);
      assert.match(order[2], /id="?okito"?[\s>]/);
      for (const script of order.slice(0, 2)) new Function(script.replace(/^<script[^>]*>|<\/script>$/g, '')); // still valid JavaScript
      assert.ok(html.split('\n').length < 100, 'the page really is minified');
      store.sql(`UPDATE "Setting" SET "Value"='False' WHERE lower("Name")='${MINIFICATION}'`);
      await store.restart();
    });

    await check('Okito down or slow: same head, fast, also after a restart', async () => {
      const before = scripts(await front()).slice(0, 3);
      for (const mode of ['down', 'slow']) {
        cdn.mode = mode;
        await store.restart();
        const start = Date.now();
        const now = scripts(await front()).slice(0, 3);
        console.log(`        ${mode}: page in ${Date.now() - start} ms`);
        assert.ok(Date.now() - start < 3000);
        assert.deepEqual(now, before);
      }
    });

    await check('Okito slow and no answer ever received: built-in default, page works', async () => {
      docker('exec', store.web, 'rm', '-rf', '/app/App_Data/OkitoCookieConsent');
      await store.restart();
      const start = Date.now();
      const order = scripts(await front());
      assert.ok(Date.now() - start < 3000);
      assert.match(order[0], /blocker\.js/);
      assert.match(order[1], /'default'/);
      assert.match(order[2], /id="okito"/);
      cdn.mode = 'ok';
      await store.restart();
      await front();
      await sleep(1500);
      assert.match(scripts(await front())[0], /\/\* Okito early blocker \*\//);
    });

    await check('early blocker off', async () => {
      await configure({ EarlyBlocker: 'false' });
      const html = await front();
      assert.ok(!html.includes('okito-early-blocker'));
      assert.match(scripts(html)[0], /__tcfapi/);
      await configure({});
    });

    await check('cookie table on the chosen topic only, and not twice', async () => {
      const [privacy, about] = ['PrivacyInfo', 'AboutUs'].map((name) => store.sql(`SELECT "Id" FROM "Topic" WHERE "SystemName"='${name}'`));
      const slug = (id) => `/${store.sql(`SELECT "Slug" FROM "UrlRecord" WHERE "EntityName"='Topic' AND "EntityId"=${id} AND "IsActive"`)}`;
      const tables = async (id) => count((await guest.get(slug(id))).text, 'data-okito-cookie-table');
      await configure({ CookieTableTopicId: privacy });
      assert.match(await configurePage(), new RegExp(`<option selected="selected" value="${privacy}">`));
      assert.equal(await tables(privacy), 1);
      assert.equal(await tables(about), 0);
      store.sql(`UPDATE "Topic" SET "Body"="Body"||'<div data-okito-cookie-table></div>' WHERE "Id"=${privacy}`);
      await store.clearCache();
      assert.equal(await tables(privacy), 1);
      await configure({ CookieTableTopicId: privacy });
    });

    await check('second store: own key, then off; the first store unchanged', async () => {
      await store.post('/Admin/Store/Create', { Name: 'Second store', Url: `http://127.0.0.1:${port}/`, Hosts: `127.0.0.1:${port},127.0.0.1`, DisplayOrder: '2', SslEnabled: 'false', save: '' });
      const id = store.sql(`SELECT "Id" FROM "Store" WHERE "Name"='Second store'`);
      const visitor = store.guest();
      visitor.url = `http://127.0.0.1:${port}`;
      const second = async () => (await visitor.get('/')).text;
      assert.ok(hasKey(await second(), KEY_A), 'inherits');

      await store.get(`/Admin/Setting/ChangeStoreScopeConfiguration?storeid=${id}`);
      // A browser does not post disabled fields: the store inherits the rest.
      await store.post(CONFIGURE, { WebsiteKey: KEY_B, WebsiteKey_OverrideForStore: 'true' });
      const html = await second();
      assert.ok(hasKey(html, KEY_B) && !html.includes(KEY_A));
      assert.match(scripts(html)[1], /__gpp/);
      assert.ok(!scripts(html)[1].includes('__tcfapi'));
      assert.ok(hasKey(await front(), KEY_A));

      await store.post(CONFIGURE, { Enabled: 'false', Enabled_OverrideForStore: 'true' });
      assert.ok(!hasOkito(await second()));
      assert.ok(hasKey(await front(), KEY_A));
      assert.equal(store.sql(`SELECT lower("Name") FROM "Setting" WHERE "Name" ILIKE 'okitosettings.%' AND "StoreId"=${id}`), 'okitosettings.enabled');
      await store.get('/Admin/Setting/ChangeStoreScopeConfiguration?storeid=0');
    });

    await check("nopCommerce's own cookie notice: warning, not switched off", async () => {
      const off = await configurePage();
      await store.setSetting('storeinformationsettings.displayeucookielawwarning', 'True');
      const on = await configurePage();
      assert.equal(count(on, 'alert-warning'), count(off, 'alert-warning') + 1);
      await configure({});
      assert.equal(store.setting('storeinformationsettings.displayeucookielawwarning'), 'True');
      await store.setSetting('storeinformationsettings.displayeucookielawwarning', 'False');
    });

    await check('widget switched off in Configuration > Widgets: nothing printed, admin warned', async () => {
      const names = store.setting(ACTIVE_WIDGETS);
      const before = count(await configurePage(), 'alert-warning');
      await store.setSetting(ACTIVE_WIDGETS, names.split(',').filter((name) => name !== PLUGIN).join(','));
      assert.ok(!hasOkito(await front()));
      assert.equal(count(await configurePage(), 'alert-warning'), before + 1);
      await store.setSetting(ACTIVE_WIDGETS, names);
      assert.ok(hasOkito(await front()));
    });

    await check('a language added later gets its texts: Turkish', async () => {
      await store.post('/Admin/Language/Create', { Name: 'Turkish', LanguageCulture: 'tr-TR', UniqueSeoCode: 'tr', FlagImageFileName: 'tr.png', Published: 'true', Rtl: 'false', DefaultCurrencyId: '0', DisplayOrder: '2', save: '' });
      const language = (culture) => store.sql(`SELECT "Id" FROM "Language" WHERE "LanguageCulture"='${culture}'`);
      await store.get(`/changelanguage/${language('tr-TR')}?returnUrl=%2F`);
      assert.match(await configurePage(), /(ı|&#x131;) test et/);
      await store.get(`/changelanguage/${language('en-US')}?returnUrl=%2F`);
    });

    await check('update from an older version: settings kept, missing texts added', async () => {
      const name = store.sql(`SELECT min(lower("ResourceName")) FROM "LocaleStringResource" WHERE "ResourceName" ILIKE '%okitocookieconsent%'`);
      store.sql(`DELETE FROM "LocaleStringResource" WHERE lower("ResourceName")='${name}'`);
      const list = '/app/App_Data/plugins.json';
      const installed = () => JSON.parse(docker('exec', store.web, 'cat', list).replace(/^﻿/, '')).InstalledPlugins.find((plugin) => plugin.SystemName === PLUGIN).Version;
      const current = installed();
      docker('exec', store.web, 'sed', '-i', `/${PLUGIN}/,/}/s/"${current}"/"0.9.0"/`, list);
      assert.equal(installed(), '0.9.0');
      await store.restart();
      assert.equal(installed(), current);
      assert.equal(store.sql(`SELECT count(*) FROM "LocaleStringResource" WHERE lower("ResourceName")='${name}'`), '2');
      assert.ok(hasKey(await front(), KEY_A));
    });

    await check('theme that does not announce the page: printed in the widget zone, once', async () => {
      const layout = '/app/Views/Shared/_Root.Head.cshtml';
      docker('exec', store.web, 'sh', '-c', `cp ${layout} /tmp/layout && sed -i '/PageRenderingEvent/d' ${layout}`);
      assert.equal(docker('exec', store.web, 'sh', '-c', `grep -c PageRenderingEvent ${layout} || true`), '0');
      await store.restart();
      const html = await front();
      const order = scripts(html);
      const at = (part) => order.findIndex((script) => script.includes(part));
      assert.equal(count(html, 'id="okito"'), 1);
      assert.ok(at('okito-early-blocker') < at('googletagmanager'), 'before Google Analytics');
      assert.ok(at('id="okito"') < at('googletagmanager'));
      docker('exec', store.web, 'cp', '/tmp/layout', layout);
      await store.restart();
    });

    // --- Connect with Okito and the admin screens (docs/connect-contract.md) ---
    const app = cdn.app;
    const local = (location) => location.replace(STUB_HOST, 'localhost');
    // What the browser does: the plugin's Connect, Okito's popup, back to Connected.
    const connect = async () => {
      const start = await store.request('/Admin/OkitoCookieConsent/Connect');
      assert.equal(start.status, 302);
      const popup = new URL(start.headers.get('location'));
      const okito = await fetch(local(popup.href), { redirect: 'manual' });
      assert.equal(okito.status, 302, await okito.text());
      const back = okito.headers.get('location');
      return { popup, back, page: (await store.get(back)).text };
    };
    const tokenInDb = () => store.sql(`SELECT "Value" FROM "Setting" WHERE lower("Name")='okitosettings.connectiontoken' AND "StoreId"=0`);
    const DASHBOARD = '/Admin/OkitoCookieConsent/Dashboard';
    const adminOrigin = `http://localhost:${port}`;
    // What the Okito page's script does: ask the plugin for the dashboard address.
    const launch = async (origin = adminOrigin) => {
      const response = await store.post('/Admin/OkitoCookieConsent/Launch', { origin }, { page: DASHBOARD });
      assert.equal(response.status, 200);
      return response.json();
    };

    await check('not connected: a Connect button; the Okito page sends to the settings', async () => {
      const html = await configurePage();
      assert.match(html, /data-okito-connect/);
      assert.match(html, /Okito account/);
      assert.match(html, /<ol class="pl-3">/, 'setup steps');
      const menu = (await store.get('/Admin')).text;
      assert.match(menu, /href="\/Admin\/OkitoCookieConsent\/Dashboard"/, 'Okito in the admin menu');
      const page = (await store.get(DASHBOARD)).text;
      assert.match(page, /data-okito-state=notConnected/);
      assert.match(page, /is not connected to Okito yet/);
      assert.ok(!page.includes('launchUrl'), 'no launch script when not connected');
      assert.deepEqual(await launch(), { status: 'notConnected' });
    });

    await check('connect: popup with the contract parameters, code exchanged, key and banner set', async () => {
      await store.setSetting('okitosettings.websitekey', '');
      await store.setSetting('okitosettings.enabled', 'False');
      cdn.log.length = 0;
      const { popup, back, page } = await connect();
      const q = popup.searchParams;
      assert.equal(popup.pathname, '/integrations/nopcommerce/connect');
      assert.equal(q.get('return_url'), `http://localhost:${port}/Admin/OkitoCookieConsent/Connected`);
      assert.match(q.get('state'), /^[A-Za-z0-9]{32,128}$/);
      assert.equal(q.get('code_challenge_method'), 'S256');
      assert.ok(q.get('site_url') && q.get('lang'));
      assert.ok(!popup.href.includes('verifier'));
      assert.match(back, /[?&]code=tr\./);
      assert.match(page, /okito: 'connected', success: true/);
      assert.match(tokenInDb(), /^okito_site_/);
      assert.equal(store.setting('okitosettings.websitekey'), KEY_A);
      assert.equal(store.setting('okitosettings.enabled'), 'True');
      assert.ok(hasKey(await front(), KEY_A), 'the banner is on right away');
      const exchange = cdn.log.find((entry) => entry.path === '/api/integrations/nopcommerce/token');
      assert.ok(exchange && !exchange.headers.authorization && !exchange.headers.cookie);
      assert.match(JSON.parse(exchange.body).code_verifier, /^[a-f0-9]{64}$/);
    });

    await check('a used or forged return does nothing', async () => {
      const token = tokenInDb();
      const { back } = await connect();
      const replay = (await store.get(back)).text;
      assert.match(replay, /success: false/);
      const forged = new URL(back);
      forged.searchParams.set('state', 'a'.repeat(64));
      assert.match((await store.get(forged.href)).text, /success: false/);
      assert.notEqual(tokenInDb(), token, 'the first return of this attempt connected');
      // another admin (a guest here) cannot finish someone's attempt
      const { back: other } = await (async () => {
        const start = await store.request('/Admin/OkitoCookieConsent/Connect');
        const okito = await fetch(local(start.headers.get('location')), { redirect: 'manual' });
        return { back: okito.headers.get('location') };
      })();
      const stranger = await guest.get(other);
      assert.ok(!/okito: 'connected'/.test(stranger.text), 'guests are sent to the login page');
    });

    await check('cancel in the popup: nothing changes', async () => {
      const token = tokenInDb();
      app.deny = true;
      const { page } = await connect();
      app.deny = false;
      assert.match(page, /success: false/);
      assert.equal(tokenInDb(), token);
    });

    await check('connected: Open Okito; the key never reaches a page', async () => {
      const token = tokenInDb();
      const html = await configurePage();
      assert.match(html, /<strong class="ml-2">localhost<\/strong>/);
      assert.match(html, /href="\/Admin\/OkitoCookieConsent\/Dashboard">Open Okito/);
      const page = (await store.get(DASHBOARD)).text;
      assert.match(page, /Loading the Okito dashboard/);
      for (const text of [html, page, JSON.stringify(await launch()), await front()]) assert.ok(!text.includes(token));
    });

    await check('Okito page: a short-lived dashboard address only this admin may frame', async () => {
      cdn.log.length = 0;
      const answer = await launch();
      assert.equal(answer.status, 'ok');
      assert.ok(answer.url.startsWith(`${store.cdnUrl}/nopcommerce-app/?launch=`));
      const call = cdn.log.find((entry) => entry.path === '/api/integrations/nopcommerce/launch');
      assert.equal(call.headers.authorization, `Bearer ${tokenInDb()}`);
      assert.ok(!call.headers.cookie);
      assert.deepEqual(JSON.parse(call.body), { origin: adminOrigin });
      const dashboard = await fetch(local(answer.url));
      assert.equal(dashboard.status, 200);
      assert.equal(dashboard.headers.get('content-security-policy'), `frame-ancestors ${adminOrigin}`);
      // a made-up origin never reaches Okito
      const before = cdn.log.length;
      assert.deepEqual(await launch('https://shop.example; frame-ancestors *'), { status: 'unreachable' });
      assert.equal(cdn.log.length, before);
    });

    await check('Okito page: closed to guests, no address without a token', async () => {
      assert.ok(!/launchUrl/.test((await guest.get(DASHBOARD)).text));
      const noToken = await store.request('/Admin/OkitoCookieConsent/Launch', { method: 'POST', body: new URLSearchParams({ origin: adminOrigin }) });
      assert.equal(noToken.status, 400);
      const asGuest = await guest.request('/Admin/OkitoCookieConsent/Launch', { method: 'POST', body: new URLSearchParams({ origin: adminOrigin }) });
      assert.ok(!(await asGuest.text()).includes('nopcommerce-app'));
    });

    await check('Okito page: a strange address from Okito is not framed', async () => {
      app.launchAnswer = { url: 'https://evil.example/nopcommerce-app/?launch=x' };
      assert.deepEqual(await launch(), { status: 'unreachable' });
      app.launchAnswer = null;
    });

    await check('Okito down: the Okito page says so quickly; the store is not affected', async () => {
      cdn.mode = 'down';
      const start = Date.now();
      const answer = await launch();
      cdn.mode = 'ok';
      assert.ok(Date.now() - start < 5000);
      assert.deepEqual(answer, { status: 'unreachable' });
    });

    await check('connection removed in Okito: the Okito page asks to connect again', async () => {
      app.tokens.clear();
      assert.deepEqual(await launch(), { status: 'revoked' });
      assert.ok(hasKey(await front(), KEY_A), 'the banner keeps working');
    });

    await check('disconnect: Okito is told, the connection is gone, the banner stays', async () => {
      await connect();
      const disconnects = app.disconnects;
      const response = await store.post('/Admin/OkitoCookieConsent/Disconnect', {}, { page: CONFIGURE });
      assert.equal(response.status, 302);
      assert.equal(app.disconnects, disconnects + 1);
      assert.equal(app.tokens.size, 0);
      assert.equal(tokenInDb(), '');
      assert.match(await configurePage(), /data-okito-connect/);
      assert.ok(hasKey(await front(), KEY_A));
    });

    await check('a store with its own connection; the others keep theirs', async () => {
      await connect();
      const id = store.sql(`SELECT "Id" FROM "Store" WHERE "Name"='Second store'`);
      await store.get(`/Admin/Setting/ChangeStoreScopeConfiguration?storeid=${id}`);
      assert.match(await configurePage(), /Connect this store/);
      await connect();
      assert.match(store.setting('okitosettings.connectiontoken', id), /^okito_site_/);
      assert.notEqual(store.setting('okitosettings.connectiontoken', id), tokenInDb());
      await store.post('/Admin/OkitoCookieConsent/Disconnect', {}, { page: CONFIGURE });
      assert.equal(store.setting('okitosettings.connectiontoken', id), '');
      assert.match(tokenInDb(), /^okito_site_/, 'the connection of all stores stays');
      await store.get('/Admin/Setting/ChangeStoreScopeConfiguration?storeid=0');
    });

    await check('no errors from the plugin in the nopCommerce log', async () => {
      assert.equal(store.sql(`SELECT "ShortMessage" FROM "Log" WHERE "LogLevelId">=40 AND ("FullMessage" ILIKE '%okito%' OR "ShortMessage" ILIKE '%okito%')`), '');
    });

    if (keep && version === versions.at(-1)) {
      console.log(`  ${passed} checks passed. Left running: ${store.url} (uninstall not tested).`);
      return;
    }

    const connectedBefore = cdn.app.tokens.size;
    await store.changePlugin('uninstall', PLUGIN);
    await check('uninstalled: settings, texts, files and scripts are gone; Okito connections ended', async () => {
      assert.ok(connectedBefore > 0);
      assert.equal(cdn.app.tokens.size, 0);
      assert.ok(!hasOkito(await front()));
      assert.equal(store.sql(`SELECT "Name" FROM "Setting" WHERE "Name" ILIKE '%okito%' OR "Value" ILIKE '%okito%'`), '');
      assert.equal(store.sql(`SELECT count(*) FROM "LocaleStringResource" WHERE "ResourceName" ILIKE '%okito%'`), '0');
      assert.equal(docker('exec', store.web, 'sh', '-c', 'ls -d /app/App_Data/OkitoCookieConsent 2>/dev/null || echo gone'), 'gone');
    });
    console.log(`  ${passed} checks passed`);
    removeStore(version);
  } finally {
    close();
  }
}

for (const [index, version] of versions.entries()) await run(version, 18500 + index);
