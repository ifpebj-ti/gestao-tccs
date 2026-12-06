const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const ts = require('typescript');
const { loadSource, root } = require('./load-source.cjs');

const { outputText } = ts.transpileModule(fs.readFileSync(path.join(root, 'src/lib/apiSession.ts'), 'utf8'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, esModuleInterop: true }
});

function sessionFixture(status = 200) {
  const api = 'https://app.example.test/api';
  const cookies = new Map();
  const requests = [];
  const redirects = [];
  const browser = { location: { protocol: 'https:', assign: url => redirects.push(url) } };
  const module = { exports: {} };
  const mockModules = {
    'next-runtime-env': { env: () => api },
    'js-cookie': { get: name => cookies.get(name), set: (name, data) => cookies.set(name, data), remove: name => cookies.delete(name) },
    '@/lib/session': loadSource('src/lib/session.ts')
  };
  vm.runInNewContext(`(function(require, module, exports) {${outputText}\n})`, {
    Headers, window: browser,
    fetch: async (url, options) => { requests.push({ url, options }); return { status }; }
  })(name => mockModules[name] ?? require(name), module, module.exports);
  return { ...module.exports, api, cookies, requests, redirects };
}

function view(overrides = {}) {
  const claims = { userId: '42', role: 'STUDENT', exp: Math.floor(Date.now() / 1000) + 3600, ...overrides };
  return `ui.${Buffer.from(JSON.stringify(claims)).toString('base64url')}.`;
}

test('o navegador guarda somente dados de apresentação com identidade e prazo válidos', () => {
  const fixture = sessionFixture();
  for (const session of ['jwt.old.signature', 'ui.invalid.', view({ role: 'UNKNOWN' }), view({ exp: 1 }), view({ userId: '0' })])
    assert.equal(fixture.storeBrowserSession(session), false);
  assert.equal(fixture.cookies.size, 0);
  assert.equal(fixture.storeBrowserSession(view()), true);
  assert.match(fixture.cookies.get('token'), /^ui\./);
});

test('dados de apresentação não são enviados como credencial', async () => {
  const fixture = sessionFixture();
  const body = new FormData();
  body.append('value', 'arquivo');
  await fixture.apiFetch(`${fixture.api}/Signature`, { method: 'POST', body, headers: { Authorization: `Bearer ${view()}` } });
  const { options } = fixture.requests[0];
  assert.equal(options.headers.get('Authorization'), null);
  assert.equal(options.headers.get('X-Gradus-Browser'), '1');
  assert.equal(options.credentials, 'include');
  assert.equal(options.body, body);
});

test('a sessão expirada limpa a apresentação e redireciona para entrar', async () => {
  const fixture = sessionFixture(401);
  fixture.storeBrowserSession(view());
  await fixture.apiFetch(`${fixture.api}/Home`, { headers: { Authorization: `Bearer ${view()}` } });
  assert.equal(fixture.cookies.has('token'), false);
  assert.deepEqual(fixture.redirects, ['/']);
});

test('a sessão do navegador não é anexada a URLs externas nem aos convites externos de banca', async () => {
  const fixture = sessionFixture();
  const options = { headers: { Authorization: 'Bearer banking-invitation-session' } };
  await fixture.apiFetch('https://other.example.test/api', {});
  await fixture.apiFetch(`${fixture.api}/Signature`, options);
  assert.equal(fixture.requests[0].options.credentials, undefined);
  assert.equal(fixture.requests[1].options, options);
});
