// Drives a disposable nopCommerce store in Docker over HTTP, as an admin does
// in the browser. Only for local test stores.
import { execFileSync } from 'node:child_process';

const EMAIL = 'admin@okito-test.invalid';
const PASSWORD = 'local-test-only-1!';

export const docker = (...args) => execFileSync('docker', args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] }).trim();
export const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

/** Removes a test store (only the containers this file creates). */
export function removeStore(version) {
  for (const name of [`okito-nop-web-${version}`, `okito-nop-db-${version}`]) {
    try { docker('rm', '-f', '-v', name); } catch { /* was not there */ }
  }
  try { docker('network', 'rm', `okito-nop-net-${version}`); } catch { /* was not there */ }
}

export class Store {
  constructor(version, port, cdnUrl) {
    Object.assign(this, { version, port, cdnUrl, url: `http://localhost:${port}`, cookies: new Map() });
    this.web = `okito-nop-web-${version}`;
    this.db = `okito-nop-db-${version}`;
  }

  /** A new visitor: no cookies. */
  guest() {
    return Object.assign(Object.create(Store.prototype), this, { cookies: new Map() });
  }

  create() {
    removeStore(this.version);
    const network = `okito-nop-net-${this.version}`;
    docker('network', 'create', network);
    docker('run', '-d', '--name', this.db, '--network', network, '-e', 'POSTGRES_PASSWORD=nop', 'postgres:17-alpine');
    // nopCommerce stops itself to apply plugin changes; Docker starts it again.
    docker('run', '-d', '--name', this.web, '--network', network, '--restart', 'always', '-p', `127.0.0.1:${this.port}:80`,
      '--add-host', 'host.docker.internal:host-gateway', '-e', `Okito__CdnBaseUrl=${this.cdnUrl}`, '-e', `Okito__AppBaseUrl=${this.cdnUrl}`,
      `nopcommerceteam/nopcommerce:${this.version}`);
  }

  async request(path, { method = 'GET', body, headers = {} } = {}) {
    const response = await fetch(new URL(path, this.url), {
      method, body, redirect: 'manual', signal: AbortSignal.timeout(300_000),
      headers: { ...headers, Cookie: [...this.cookies].map(([name, value]) => `${name}=${value}`).join('; ') },
    });
    for (const cookie of response.headers.getSetCookie()) {
      const [, name, value] = /^([^=]+)=([^;]*)/.exec(cookie);
      this.cookies.set(name, value);
    }
    return response;
  }

  /** Follows redirects inside the store; returns { status, text, path }. */
  async get(path) {
    for (let i = 0; i < 6; i++) {
      const response = await this.request(path);
      const location = response.headers.get('location');
      if (response.status < 300 || response.status >= 400 || !location) return { status: response.status, text: await response.text(), path };
      path = new URL(location, new URL(path, this.url)).href;
    }
    throw new Error(`Too many redirects: ${path}`);
  }

  async token(path) {
    const { text } = await this.get(path);
    const match = /name="?__RequestVerificationToken"?[^>]*value="?([^"\s>]+)/.exec(text);
    if (!match) throw new Error(`No antiforgery token on ${path}`);
    return match[1];
  }

  /** Posts a form with the antiforgery token of the page it is on. */
  async post(path, fields, { page = path, token } = {}) {
    const body = new URLSearchParams({ ...fields, __RequestVerificationToken: token ?? await this.token(page) });
    return this.request(path, { method: 'POST', body });
  }

  async waitUntilUp(path = '/', timeout = 300_000) {
    const end = Date.now() + timeout;
    while (Date.now() < end) {
      try {
        if ((await this.get(path)).status === 200) return;
      } catch { /* starting */ }
      await sleep(1000);
    }
    throw new Error(`${this.web} did not start:\n${docker('logs', '--tail', '40', this.web)}`);
  }

  startedAt() { return docker('inspect', '-f', '{{.State.StartedAt}}', this.web); }

  /** Runs an action that restarts the store and waits until it is back. */
  async restarted(action) {
    const before = this.startedAt();
    await action();
    for (let i = 0; i < 120 && this.startedAt() === before; i++) await sleep(1000);
    if (this.startedAt() === before) throw new Error('The store did not restart.');
    await this.waitUntilUp();
  }

  restart() { return this.restarted(() => docker('restart', this.web)); }

  async install() {
    await this.waitUntilUp('/install');
    await this.restarted(async () => {
      const response = await this.post('/install', {
        AdminEmail: EMAIL, AdminPassword: PASSWORD, ConfirmPassword: PASSWORD, Country: 'US-en-US',
        InstallSampleData: 'false', SubscribeNewsletters: 'false', InstallRegionalResources: 'false',
        DataProvider: 'PostgreSQL', CreateDatabaseIfNotExists: 'true', ConnectionStringRaw: 'false',
        ServerName: this.db, DatabaseName: 'nop', Username: 'postgres', Password: 'nop', IntegratedSecurity: 'false', UseCustomCollation: 'false',
      });
      const errors = /validation-summary-errors[^>]*>([\s\S]*?)<\/div>/.exec(await response.text())?.[1].replace(/<[^>]+>/g, ' ').trim();
      if (errors) throw new Error(`Installation failed: ${errors}`);
      await this.request('/install/restartapplication');
    });
  }

  async login() {
    await this.post('/login', { Email: EMAIL, Password: PASSWORD, RememberMe: 'false' });
    const { path, status } = await this.get('/Admin');
    if (status !== 200 || /login/i.test(path)) throw new Error('The admin login failed.');
  }

  async uploadPlugin(zipName, zip) {
    const body = new FormData();
    body.append('__RequestVerificationToken', await this.token('/Admin/Plugin/List'));
    body.append('archivefile', new Blob([zip], { type: 'application/zip' }), zipName);
    await this.request('/Admin/Plugin/UploadPluginsAndThemes', { method: 'POST', body });
    if (!(await this.get('/Admin/Plugin/List')).text.includes('1 plugins')) throw new Error('The upload failed.');
    // nopCommerce lists an uploaded plugin only after a restart.
    await this.restartFromAdmin();
  }

  /** What the admin's "Restart application" button and page do. */
  restartFromAdmin() {
    return this.restarted(() => this.request('/Admin/Common/RestartApplication'));
  }

  /** "install" or "uninstall", then "Restart application to apply changes". */
  async changePlugin(action, systemName) {
    await this.post('/Admin/Plugin/List', { [`${action}-plugin-link-${systemName}`]: '' });
    await this.post('/Admin/Plugin/List', { 'plugin-apply-changes': '' });
    await this.restartFromAdmin();
    await this.login();
  }

  sql(query) {
    return docker('exec', this.db, 'psql', '-U', 'postgres', '-d', 'nop', '-qAt', '-v', 'ON_ERROR_STOP=1', '-c', query);
  }

  setting(name, storeId = 0) {
    return this.sql(`SELECT "Value" FROM "Setting" WHERE lower("Name")='${name}' AND "StoreId"=${storeId}`);
  }

  /** Changes a setting the way another admin page would, and clears the cache. */
  async setSetting(name, value, storeId = 0) {
    this.sql(`DELETE FROM "Setting" WHERE lower("Name")='${name}' AND "StoreId"=${storeId};
      INSERT INTO "Setting" ("Name","Value","StoreId") VALUES ('${name}','${value.replaceAll("'", "''")}',${storeId});`);
    await this.clearCache();
  }

  async clearCache() {
    await this.post('/Admin/Common/ClearCache', { returnUrl: '/Admin' }, { page: '/Admin' });
  }
}
