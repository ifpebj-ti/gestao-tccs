// Verify the built application over HTTP without publishing a port outside loopback.
const assert = require('node:assert/strict');
const path = require('node:path');
const http = require('node:http');

function verifyScriptNonces(node, nonce) {
  if (node.tagName === 'script' && !node.attrs.some(attr => attr.name === 'src') &&
      node.childNodes.some(child => child.nodeName === '#text' && child.value.trim())) {
    assert.equal(node.attrs.find(attr => attr.name === 'nonce')?.value, nonce, 'An inline script lacks the CSP nonce');
    return 1;
  }
  return (node.childNodes ?? []).reduce((count, child) => count + verifyScriptNonces(child, nonce), 0);
}

function verifyTransportHeaders(response) {
  assert.equal(response.headers.get('strict-transport-security'), 'max-age=63072000');
  assert.equal(response.headers.get('x-powered-by'), null);
}

async function main() {
  process.env.NODE_ENV = 'production';
  process.env.NEXT_TELEMETRY_DISABLED = '1';
  const directory = path.resolve(process.argv[2] || 'frontend');
  const next = require(path.join(directory, 'node_modules/next'));
  const { parse } = require(path.join(directory, 'node_modules/parse5'));
  const app = next({ dev: false, dir: directory, hostname: '127.0.0.1', port: 0 });
  let server;
  try {
    await app.prepare();
    server = http.createServer(app.getRequestHandler());
    await new Promise((resolve, reject) => {
      server.once('error', reject);
      server.listen(0, '127.0.0.1', resolve);
    });
    const origin = `http://127.0.0.1:${server.address().port}`;
    const request = pathname => fetch(new URL(pathname, origin), {
      signal: AbortSignal.timeout(15000),
      redirect: 'manual'
    });
    const response = await request('/');
    assert.equal(response.status, 200);
    verifyTransportHeaders(response);
    assert.equal(response.headers.get('x-frame-options'), 'DENY');
    assert.equal(response.headers.get('x-content-type-options'), 'nosniff');
    assert.equal(response.headers.get('referrer-policy'), 'no-referrer');
    assert.equal(response.headers.get('permissions-policy'), 'camera=(), microphone=(), geolocation=()');
    const csp = response.headers.get('content-security-policy') || '';
    assert.match(csp, /(?:^|; )default-src 'self'(?:;|$)/);
    assert.match(csp, /frame-ancestors 'none'/);
    assert.match(csp, /object-src 'none'/);
    assert.match(csp, /form-action 'self'/);
    assert.doesNotMatch(csp, /(?:^|; )script-src[^;]*'unsafe-(?:inline|eval)'/);
    const nonce = /script-src 'self' 'nonce-([a-f0-9]+)'/.exec(csp)?.[1];
    assert.ok(nonce, 'A production script nonce is required');
    const html = await response.text();
    assert.ok(verifyScriptNonces(parse(html), nonce) > 0, 'Expected inline bootstrap scripts');
    const secondResponse = await request('/');
    const secondNonce = /script-src 'self' 'nonce-([a-f0-9]+)'/.exec(secondResponse.headers.get('content-security-policy') || '')?.[1];
    assert.ok(secondNonce && secondNonce !== nonce, 'The CSP nonce must change between requests');
    await secondResponse.body?.cancel();
    const redirect = await request('/homePage');
    assert.equal(redirect.status, 307);
    verifyTransportHeaders(redirect);
    await redirect.body?.cancel();
    const notFound = await request('/__security-header-check-not-found');
    assert.equal(notFound.status, 404);
    verifyTransportHeaders(notFound);
    await notFound.body?.cancel();
    console.log('PASS: security headers on HTTP 200, 307 and 404; fresh CSP nonces match the login page HTML.');
  } finally {
    if (server) {
      server.closeAllConnections();
      await new Promise(resolve => server.close(resolve));
    }
    await app.close();
  }
}

main().catch(error => { console.error(error.message); process.exitCode = 1; });
