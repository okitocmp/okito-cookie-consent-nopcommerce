// A stand-in for app.okito.com: the connect popup, the code exchange, the
// dashboard launch and a dashboard page for the admin frame
// (docs/connect-contract.md).
// It follows the real server's rules where the plugin depends on them: PKCE,
// single-use codes, the exact redirect_uri, bearer keys bound to one website.
import { createHash, randomBytes } from 'node:crypto';

const WEBSITE_ID = 'w-1';

export function createAppState(websiteKey) {
  return {
    websiteKey,
    codes: new Map(),
    tokens: new Set(),
    disconnects: 0,
    deny: false,
    launches: new Map(), // launch token -> admin origin
    launchAnswer: null, // set to force a strange answer
  };
}

const json = (send, status, body) => send(status, 'application/json', JSON.stringify(body));
const sha256 = (text) => createHash('sha256').update(text, 'ascii').digest('base64url');

/** Answers an app.okito.com request; false when the path is not one of them. */
export function handleApp(app, request, url, body, send, origin) {
  const path = url.pathname;
  const redirect = (location) => send(302, 'text/plain', '', { Location: location });

  if (path === '/integrations/nopcommerce/connect') {
    const q = url.searchParams;
    const returnUrl = q.get('return_url') ?? '';
    const valid = /^https?:\/\//.test(returnUrl) && /\/Admin\/OkitoCookieConsent\/Connected$/i.test(new URL(returnUrl).pathname)
      && /^[A-Za-z0-9]{32,128}$/.test(q.get('state') ?? '') && (q.get('code_challenge') ?? '').length === 43
      && q.get('code_challenge_method') === 'S256';
    if (!valid) return send(400, 'text/html', '<p>Bad request</p>');

    const back = new URL(returnUrl);
    back.searchParams.set('state', q.get('state'));
    if (app.deny) {
      back.searchParams.set('error', 'access_denied');
      return redirect(back.href);
    }
    const code = `tr.${randomBytes(32).toString('base64url')}`;
    app.codes.set(code, { challenge: q.get('code_challenge'), returnUrl, siteUrl: q.get('site_url'), storeName: q.get('store_name') });
    back.searchParams.set('code', code);
    return redirect(back.href);
  }

  if (path === '/api/integrations/nopcommerce/token' && request.method === 'POST') {
    let data;
    try { data = JSON.parse(body); } catch { return json(send, 400, { error: 'invalid_request' }); }
    const grant = app.codes.get(data.code);
    app.codes.delete(data.code); // burned by the first attempt
    if (!grant || sha256(data.code_verifier ?? '') !== grant.challenge || data.redirect_uri !== grant.returnUrl) {
      return json(send, 400, { error: 'invalid_grant' });
    }
    const token = `okito_site_${randomBytes(32).toString('base64url')}`;
    app.tokens.add(token);
    return json(send, 200, {
      accessToken: token, apiBaseUrl: origin, connectionId: `c-${app.tokens.size}`,
      website: { id: WEBSITE_ID, domain: 'localhost', websiteKey: app.websiteKey },
    });
  }

  if (path === '/nopcommerce-app/') {
    const launch = url.searchParams.get('launch') ?? '';
    const frameOrigin = app.launches.get(launch);
    const headers = {
      'Content-Security-Policy': `frame-ancestors ${frameOrigin ?? "'none'"}`,
      'Referrer-Policy': 'no-referrer',
    };
    if (!frameOrigin) return send(401, 'text/html', '<p>Launch expired</p>', headers);
    return send(200, 'text/html', `<!DOCTYPE html><title>Okito</title><h1 id="okito-stub-dashboard">Okito dashboard of localhost</h1>
<button id="expire" onclick="parent.postMessage({type:'okito:session-expired'},'*')">End session</button>`, headers);
  }

  if (!path.startsWith('/api/') || path.startsWith('/api/embed/')) return false;

  const token = /^Bearer (\S+)$/.exec(request.headers.authorization ?? '')?.[1];
  if (!token || !app.tokens.has(token)) return json(send, 401, { error: 'CONNECTION_REVOKED', code: 'CONNECTION_REVOKED' });
  const scoped = url.searchParams.get('websiteId');
  if ((scoped && scoped !== WEBSITE_ID) || (/^\/api\/websites\/([^/]+)/.exec(path)?.[1] ?? WEBSITE_ID) !== WEBSITE_ID) {
    return json(send, 403, { error: 'WEBSITE_SCOPE', code: 'WEBSITE_SCOPE' });
  }

  const route = `${request.method} ${path}`;
  let data = {};
  try { data = body ? JSON.parse(body) : {}; } catch { /* no body */ }
  switch (true) {
    case route === 'GET /api/integrations/nopcommerce/connection':
      return json(send, 200, { connectionId: 'c-1', website: { id: WEBSITE_ID, domain: 'localhost', websiteKey: app.websiteKey }, connectedAt: new Date().toISOString(), connectedBy: { name: 'Test' } });
    case route === 'POST /api/integrations/nopcommerce/disconnect':
      app.tokens.delete(token);
      app.disconnects++;
      return send(204, 'text/plain', '');
    case route === 'POST /api/integrations/nopcommerce/launch': {
      if (app.launchAnswer) return json(send, 200, app.launchAnswer);
      const adminOrigin = data.origin;
      if (typeof adminOrigin !== 'string' || !/^https?:\/\/[a-z0-9.-]+(:\d{1,5})?$/.test(adminOrigin)) return json(send, 400, { error: 'INVALID_ORIGIN', code: 'INVALID_ORIGIN' });
      const launch = randomBytes(24).toString('base64url');
      app.launches.set(launch, adminOrigin);
      return json(send, 200, { url: `${origin}/nopcommerce-app/?launch=${launch}`, expiresAt: new Date(Date.now() + 60_000).toISOString() });
    }
    default:
      return json(send, 403, { error: 'API_KEY_SCOPE', code: 'API_KEY_SCOPE' });
  }
}
