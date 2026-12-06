const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const ts = require('typescript');
const React = require('react');
const { root } = require('./load-source.cjs');

const source = fs.readFileSync(path.join(root,
  'src/app/(auth)/ongoingTCCs/signatures/SignaturesClient.tsx'), 'utf8');
const { outputText } = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, jsx: ts.JsxEmit.ReactJSX, esModuleInterop: true }
});

function renderWorkflow(workflow, status = 204) {
  const requests = [];
  const notifications = [];
  const updates = [];
  const effects = [];
  const response = {
    ok: status === 204,
    status,
    json: async () => ({ ...workflow, infoTcc: { title: 'TCC' } })
  };
  const states = ['TCC', workflow, false, false, 0, false];
  let stateIndex = 0;
  const fetchFixture = async (url, options) => {
    requests.push({ url, method: options.method ?? 'GET', authorization: options.headers.Authorization });
    return options.method === 'POST' ? response : { ...response, ok: true };
  };
  const mockModules = {
    react: {
      ...React,
      useState: () => {
        const index = stateIndex++;
        return [states[index], value => { updates.push([index, value]); }];
      },
      useEffect: effect => effects.push(effect)
    },
    'next/navigation': { useSearchParams: () => new URLSearchParams({ id: '42' }) },
    'next-runtime-env': { env: () => '/api' },
    'js-cookie': { get: () => 'test-session' },
    '@/lib/apiSession': { apiFetch: fetchFixture },
    'react-toastify': {
      toast: { error: message => notifications.push(['error', message]), success: message => notifications.push(['success', message]) }
    }
  };
  const module = { exports: {} };
  const load = vm.runInNewContext(`(function (require, module, exports) { ${outputText}\n })`);
  load(name => mockModules[name] ?? (name.startsWith('@/') ? {} : require(name)), module, module.exports);
  const render = module.exports.default();
  const button = React.Children.toArray(render.props.children).find(child => child.type === 'button');
  effects.forEach(effect => effect());
  return { button, requests, notifications, updates };
}

test('consultar assinaturas faz somente leituras e só oferece avanço para o TCC autorizado', () => {
  for (const workflow of [
    { tccId: 42, canAdvanceDevelopment: false, signatures: [] },
    { tccId: 43, canAdvanceDevelopment: true, signatures: [] }
  ]) {
    const { button, requests } = renderWorkflow(workflow);
    assert.equal(button, undefined);
    assert.deepEqual(requests.map(request => request.method), ['GET', 'GET']);
  }
});

test('o orientador avança por POST explícito e recarrega o fluxo quando a etapa muda', async () => {
  for (const status of [204, 409]) {
    const { button, requests, notifications, updates } = renderWorkflow({ tccId: 42, canAdvanceDevelopment: true, signatures: [] }, status);
    assert.equal(button.props.type, 'button');
    assert.deepEqual(requests.map(request => request.method), ['GET', 'GET']);
    await button.props.onClick();
    assert.deepEqual(requests.at(-1), {
      url: '/api/Tcc/42/workflow/advance-development', method: 'POST', authorization: 'Bearer test-session'
    });
    assert.equal(notifications.at(-1)[0], status === 204 ? 'success' : 'error');
    assert.ok(updates.some(([index, value]) => index === 4 && typeof value === 'function' && value(0) === 1));
  }
});
