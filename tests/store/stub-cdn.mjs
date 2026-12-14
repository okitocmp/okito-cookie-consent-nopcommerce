// A local stand-in for cdn.okito.com and app.okito.com (stub-app.mjs), so a
// test store never sends consent or page views to Okito and "Okito is down"
// can be tested.
//
//   node stub-cdn.mjs [port]
//
// It knows two sites: okito-aaaaaa-111111-d (IAB TCF) and okito-bbbbbb-222222-d
// (US State Laws). GET /control?mode=ok|down|slow|paused switches its
// behaviour, GET /log lists the requests it got.
import { existsSync, readFileSync } from 'node:fs';
import http from 'node:http';
import { pathToFileURL } from 'node:url';
import { createAppState, handleApp } from './stub-app.mjs';

const REGIONS = ['AT', 'BE', 'BG', 'HR', 'CY', 'CZ', 'DK', 'EE', 'FI', 'FR', 'DE', 'GR', 'HU', 'IE', 'IT', 'LV', 'LT', 'LU', 'MT', 'NL', 'PL', 'PT', 'RO', 'SK', 'SI', 'ES', 'SE', 'IS', 'LI', 'NO', 'GB', 'CH', 'TR', 'BR', 'CA', 'ZA', 'AU', 'SA', 'AR', 'AD', 'FO', 'KR', 'CN', 'IN', 'US'];
const answer = (tcfStub, gppStub, regions) => ({
  success: true, tcfStub, gppStub,
  consentMode: { mode: 'advanced', regions, elsewhere: 'granted', adsDataRedaction: true, urlPassthrough: false },
});

const SITES = {
  'okito-aaaaaa-111111-d': answer(true, false, REGIONS),
  'okito-bbbbbb-222222-d': answer(false, true, REGIONS.filter((code) => code !== 'US')),
};

// OKITO_STUB_BLOCKER may name a copy of the real blocker.js, to test what
// nopCommerce's HTML minification does to it.
const BLOCKER_FILE = process.env.OKITO_STUB_BLOCKER;
const BLOCKER = BLOCKER_FILE && existsSync(BLOCKER_FILE)
  ? readFileSync(BLOCKER_FILE, 'utf8')
  : '/* Okito early blocker */\n(function(){window.__okitoEarlyBlocker="stub";})();\n';

// Enough of the banner script to see in a browser that it ran, and after what.
const banner = (key) => `(function(){
  window.__okitoStub={key:${JSON.stringify(key)},blocker:!!window.__okitoEarlyBlocker,inline:window.__okitoInlineConsent||null,
    tcf:typeof window.__tcfapi,gpp:typeof window.__gpp,commands:(window.dataLayer||[]).map(function(e){return [].slice.call(e)})};
  function show(){
    var b=document.createElement('div');b.id='okito-stub-banner';b.textContent='Okito test banner '+${JSON.stringify(key)};
    b.style.cssText='position:fixed;bottom:0;left:0;right:0;padding:24px;background:#114b98;color:#fff;z-index:99999';document.body.appendChild(b);
    document.querySelectorAll('[data-okito-cookie-table]').forEach(function(n){n.textContent='Okito test cookie table';});
  }
  document.readyState==='loading'?document.addEventListener('DOMContentLoaded',show):show();
})();`;

export function startStubCdn(port = 18191, origin = `http://host.docker.internal:${port}`) {
  const state = { mode: 'ok', log: [], app: createAppState('okito-aaaaaa-111111-d') };
  const server = http.createServer(async (request, response) => {
    const url = new URL(request.url, 'http://stub');
    const send = (status, type, body, headers = {}) => {
      response.writeHead(status, { 'Content-Type': type, ...headers });
      response.end(body);
    };
    let body = '';
    for await (const chunk of request) body += chunk;
    if (url.pathname === '/control') {
      state.mode = url.searchParams.get('mode');
      return send(200, 'text/plain', state.mode);
    }
    if (url.pathname === '/log') return send(200, 'application/json', JSON.stringify(state.log, null, 2));

    state.log.push({ method: request.method, path: request.url, headers: request.headers, body });
    if (state.mode === 'down') return request.socket.destroy();
    if (state.mode === 'slow') return undefined; // never answers
    if (handleApp(state.app, request, url, body, send, origin) !== false) return undefined;

    const embed = /^\/api\/embed\/([^/]+)\/tcf-stub$/.exec(url.pathname);
    if (embed) {
      const site = SITES[embed[1]];
      if (!site) return send(404, 'application/json', '{"success":false,"error":"NOT_FOUND"}');
      const paused = { success: true, tcfStub: false, gppStub: false, temporary: true };
      return send(200, 'application/json', JSON.stringify(state.mode === 'paused' ? paused : site));
    }
    if (/^\/js\/[^/]+\/blocker\.js$/.test(url.pathname)) return send(200, 'application/javascript', BLOCKER);

    const script = /^\/js\/([^/]+)$/.exec(url.pathname);
    if (script && SITES[script[1]]) return send(200, 'application/javascript', banner(script[1]));
    return send(404, 'application/javascript', '// Website not found');
  });
  return new Promise((resolve) => {
    server.listen(port, () => resolve({ state, close: () => { server.closeAllConnections(); server.close(); } }));
  });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const port = Number(process.argv[2] ?? 18191);
  await startStubCdn(port);
  console.log(`Stub CDN on http://localhost:${port}`);
}
