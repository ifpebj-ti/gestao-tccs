const { test } = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const { candidateTag, validateCandidate, publicationPlan, Registry, releasePreflight, verifyReleaseSource, recoveryNotes,
  assembleRelease, promoteRelease, badgePayload, main } = require('../controlled-publication.cjs');

const sha = 'a'.repeat(40);
const env = { GITHUB_SHA: sha, GITHUB_RUN_ID: '12345', GITHUB_RUN_ATTEMPT: '1',
  GITHUB_REPOSITORY_OWNER: 'IFPEBJ-TI', REPOSITORY_VISIBILITY: 'public',
  PUBLISH_CANDIDATES: 'false', CANDIDATE_API_URL: 'http://127.0.0.1:8080/api' };
const image = 'ghcr.io/ifpebj-ti/gestaotccs-frontend';
const digest = bytes => `sha256:${crypto.createHash('sha256').update(bytes).digest('hex')}`;
const json = data => JSON.stringify(data);

test('recovery uses only the current changelog entry for an unpublished manifest version', () => {
  const changelog = '# Changelog\n\n## [2.17.0](comparison)\n\n### Fixes\n\n* Correção\n\n## [2.16.0](previous)\n\n* Histórico';
  assert.equal(recoveryNotes('2.17.0', '2.16.0', '2.17.0', changelog), '### Fixes\n\n* Correção');
  assert.throws(() => recoveryNotes('2.18.0', '2.16.0', '2.17.0', changelog), /manifest/);
  for (const published of ['2.17.0', '2.18.0', '3.0.0']) {
    assert.throws(() => recoveryNotes('2.17.0', published, '2.17.0', changelog), /newer/);
  }
  assert.throws(() => recoveryNotes('2.17.0', '2.16.0', '2.17.0', '## [2.16.0](previous)\n* Histórico'), /changelog/);
  assert.throws(() => recoveryNotes('2.17.0', '2.16.0', '2.17.0', '## [2.17.0](comparison)'), /notes/);
});

test('publication is off by default and requires the exact selected SHA when enabled', () => {
  assert.equal(publicationPlan(env).publish, false);
  for (const confirmation of ['', 'main', 'a'.repeat(7), 'b'.repeat(40)]) {
    assert.throws(() => publicationPlan({ ...env, PUBLISH_CANDIDATES: 'true', CONFIRM_SHA: confirmation }));
  }
  assert.equal(publicationPlan({ ...env, PUBLISH_CANDIDATES: 'true', CONFIRM_SHA: sha }).publish, true);
});

test('budget guard rejects non-public or missing visibility', () => {
  for (const visibility of ['private', 'internal', '', undefined]) {
    assert.throws(() => publicationPlan({ ...env, REPOSITORY_VISIBILITY: visibility }));
  }
});

test('only tags tied to this full SHA, run and attempt can reach publication commands', () => {
  const tag = candidateTag(env);
  for (const value of [tag, `${tag}-amd64`, `${tag}-arm64`]) assert.equal(validateCandidate(value, env), value);
  for (const value of ['latest', '2.12.0', '2.13.0', 'validation', `${tag}-ppc64le`,
    candidateTag({ ...env, GITHUB_RUN_ID: '12346' }), candidateTag({ ...env, GITHUB_RUN_ATTEMPT: '2' })]) {
    assert.throws(() => validateCandidate(value, env));
  }
  assert.throws(() => candidateTag({ ...env, GITHUB_SHA: 'a'.repeat(7) }));
  assert.throws(() => candidateTag({ ...env, GITHUB_RUN_ID: '1; curl example.com' }));
});

test('API build argument rejects credentials, non-HTTP URLs and multiline values', () => {
  for (const url of ['file:///etc/passwd', 'https://user:password@example.com/api', 'https://example.com/api\nINJECTED=1']) {
    assert.throws(() => publicationPlan({ ...env, CANDIDATE_API_URL: url }));
  }
});

for (const status of [200, 401, 403, 429, 500, 503]) {
  test(`existence check fails closed for HTTP ${status}`, async () => {
    const registry = new Registry(image, { env: {}, fetcher: async url => url.includes('/token?')
      ? new Response(json({ token: 'test-only' })) : new Response(null, { status }) });
    await assert.rejects(registry.assertAbsent(candidateTag(env)));
  });
}

test('only an authenticated manifest HEAD with HTTP 404 establishes absence', async () => {
  const requests = [];
  const registry = new Registry(image, { env: {}, fetcher: async (url, options) => {
    requests.push({ url, options });
    return url.includes('/token?') ? new Response(json({ token: 'test-only' })) : new Response(null, { status: 404 });
  } });
  await registry.assertAbsent(candidateTag(env));
  assert.equal(requests[1].options.method, 'HEAD');
  assert.equal(requests[1].options.headers.Authorization, 'Bearer test-only');
});

test('token failure is not mistaken for an absent image', async () => {
  const registry = new Registry(image, { env: {}, fetcher: async () => new Response(null, { status: 403 }) });
  await assert.rejects(registry.assertAbsent(candidateTag(env)), /authentication failed/);
});

function fixture(arches, revisions = arches.map(() => sha), badDigest = false, declaredArches = arches) {
  const files = new Map();
  const manifests = arches.map((arch, index) => {
    const config = json({ os: 'linux', architecture: arch, config: { Labels: { 'org.opencontainers.image.revision': revisions[index] } } });
    const configDigest = digest(config);
    files.set(`/blobs/${configDigest}`, config);
    const manifest = json({ schemaVersion: 2, config: { digest: configDigest }, layers: [] });
    const manifestDigest = digest(manifest);
    files.set(`/manifests/${manifestDigest}`, manifest);
    return { digest: manifestDigest, platform: { os: 'linux', architecture: declaredArches[index] } };
  });
  const root = json({ schemaVersion: 2, manifests });
  files.set('/manifests/candidate', root);
  return new Registry(image, { env: {}, fetcher: async url => {
    if (url.includes('/token?')) return new Response(json({ token: 'test-only' }));
    const key = new URL(url).pathname.replace(`/v2/ifpebj-ti/gestaotccs-frontend`, '');
    const body = files.get(key);
    assert.ok(body, `Unexpected registry request: ${key}`);
    return new Response(body, { headers: key.includes('/manifests/')
      ? { 'docker-content-digest': badDigest ? `sha256:${'0'.repeat(64)}` : digest(body) } : {} });
  } });
}

test('verifies actual image configurations for both platforms and the approved revision', async () => {
  const result = await fixture(['amd64', 'arm64']).verify('candidate', ['amd64', 'arm64'], sha);
  assert.deepEqual(result.images.map(item => item.platform), ['linux/amd64', 'linux/arm64']);
});

test('rejects missing, unexpected and duplicate platforms', async () => {
  for (const arches of [['amd64'], ['amd64', 'ppc64le'], ['amd64', 'amd64']]) {
    await assert.rejects(fixture(arches).verify('candidate', ['amd64', 'arm64'], sha));
  }
});

test('rejects a different commit and corrupted registry content', async () => {
  await assert.rejects(fixture(['amd64', 'arm64'], [sha, 'b'.repeat(40)]).verify('candidate', ['amd64', 'arm64'], sha));
  await assert.rejects(fixture(['amd64'], [sha], true).inspect('candidate'), /digest mismatch/);
});

test('rejects an index that swaps platform descriptors even when both image configs exist', async () => {
  await assert.rejects(fixture(['amd64', 'arm64'], undefined, false, ['arm64', 'amd64'])
    .verify('candidate', ['amd64', 'arm64'], sha), /Index architecture differs/);
});

test('index descriptors cannot redirect verification to a mutable tag', async () => {
  const registry = new Registry(image, { env: {}, fetcher: async url => url.includes('/token?')
    ? new Response(json({ token: 'test-only' }))
    : new Response(json({ manifests: [{ digest: 'latest', platform: { os: 'linux', architecture: 'amd64' } }] })) });
  await assert.rejects(registry.inspect('candidate'), /immutable digest/);
});

test('assembly cannot invoke Docker when publication is disabled or confirmation is missing', async () => {
  await assert.rejects(main(['assemble'], env), /disabled/);
  await assert.rejects(main(['assemble'], { ...env, PUBLISH_CANDIDATES: 'true' }), /confirmation/);
});

test('registry host and image names are restricted to the two intended packages', () => {
  for (const name of ['docker.io/example/app', 'ghcr.io/ifpebj-ti/other-image', 'ghcr.io/ifpebj-ti/gestaotccs-frontend;echo']) {
    assert.throws(() => new Registry(name));
  }
});

test('candidate workflow cannot be started by a push, merge, release or schedule', () => {
  const workflow = fs.readFileSync(path.join(__dirname, '../../.github/workflows/multiarch-publication.yml'), 'utf8');
  const events = workflow.match(/^on:\r?\n([\s\S]*?)(?=^\S)/m)?.[1];
  assert.ok(events);
  assert.match(events, /^  workflow_dispatch:/m);
  assert.doesNotMatch(events, /^  (?:push|pull_request|pull_request_target|release|schedule|workflow_run|workflow_call):/m);
  assert.doesNotMatch(workflow, /PORTAINER_WEBHOOK|softprops\/action-gh-release|gh api|cache-to:/);
  // Retain only the small vulnerability report, never build records or images.
  assert.equal((workflow.match(/uses: actions\/upload-artifact@/g) || []).length, 1);
  assert.match(workflow, /path: \$\{\{ runner.temp \}\}\/candidate-image-scan.json/);
  assert.match(workflow, /retention-days: 14/);
  assert.match(workflow, /node scripts\/security-gate.cjs trivy/);
  assert.doesNotMatch(workflow, /--severity CRITICAL --exit-code 1/);
  assert.match(workflow, /umask 077/);
  assert.match(workflow, /VSTEST_ARTIFACTS_DIRECTORY=\$\(mktemp -d/);
  assert.doesNotMatch(workflow, /VSTEST_DISABLE_ARTIFACTS_DIRECTORY_VERIFICATION/);
  assert.match(workflow, /DOCKER_BUILD_RECORD_UPLOAD: 'false'/);
});

test('production keeps releases and a separate opt-in deployment; candidates remain isolated', () => {
  const workflow = fs.readFileSync(path.join(__dirname, '../../.github/workflows/production.yml'), 'utf8');
  const events = workflow.match(/^on:\r?\n([\s\S]*?)(?=^\S)/m)?.[1];
  assert.match(events, /push:/);
  assert.match(events, /branches: \[main\]/);
  assert.match(events, /[.]release-please-manifest[.]json/);
  assert.match(workflow, /googleapis\/release-please-action/);
  assert.match(workflow, /PORTAINER_WEBHOOK_BACKEND/);
  assert.match(workflow, /PORTAINER_WEBHOOK_FRONTEND/);
  assert.match(workflow, /assemble-release/);
  assert.match(workflow, /promote-release/);
  assert.doesNotMatch(workflow, /vars\.NEXT_PUBLIC_API_URL|PUBLIC_API_URL/);
});

const releaseEnv = { ...env, GITHUB_REPOSITORY: 'ifpebj-ti/gestao-tccs' };

function releaseMocks(failVerification = () => false) {
  const writes = [];
  const reads = [];
  return { writes, reads, options: {
    fetcher: async () => new Response(null, { status: 404 }),
    createManifest: args => writes.push(args),
    registryFactory: name => ({
      assertAbsent: async tag => { reads.push(`absent:${name}:${tag}`); },
      verify: async (tag, arches, revision) => {
        reads.push(`verify:${name}:${tag}`);
        assert.equal(revision, sha);
        if (failVerification(name, tag)) throw new Error('Verification failed');
        return { digest: `sha256:${name.endsWith('backend') ? 'b'.repeat(64) : 'f'.repeat(64)}` };
      }
    })
  } };
}

test('release preflight refuses existing Git tags and authentication/service failures', async () => {
  for (const status of [200, 401, 403, 429, 500]) {
    const mocks = releaseMocks();
    mocks.options.fetcher = async () => new Response(null, { status });
    await assert.rejects(releasePreflight('2.13.0', releaseEnv, mocks.options));
    assert.equal(mocks.reads.length, 0);
    assert.equal(mocks.writes.length, 0);
  }
});

test('release preflight checks both package version tags and rejects existing images', async () => {
  const mocks = releaseMocks();
  await releasePreflight('2.13.0', releaseEnv, mocks.options);
  assert.equal(mocks.reads.filter(item => item.startsWith('absent:')).length, 2);
  mocks.options.registryFactory = () => ({ assertAbsent: async () => { throw new Error('Tag exists'); } });
  await assert.rejects(releasePreflight('2.13.0', releaseEnv, mocks.options));
  await assert.rejects(releasePreflight('latest', releaseEnv, mocks.options));
});

test('checks the real commit behind lightweight and annotated Git release tags', async () => {
  await verifyReleaseSource('2.13.0', releaseEnv,
    async () => new Response(json({ object: { type: 'commit', sha } })));
  let calls = 0;
  await verifyReleaseSource('2.13.0', releaseEnv, async url => {
    calls++;
    return new Response(json({ object: url.includes('/git/ref/')
      ? { type: 'tag', sha: 'c'.repeat(40) } : { type: 'commit', sha } }));
  });
  assert.equal(calls, 2);
});

test('wrong Git release commit or unavailable API blocks promotion', async () => {
  await assert.rejects(verifyReleaseSource('2.13.0', releaseEnv,
    async () => new Response(json({ object: { type: 'commit', sha: 'b'.repeat(40) } }))));
  await assert.rejects(verifyReleaseSource('2.13.0', releaseEnv, async () => new Response(null, { status: 403 })));
});

test('no SemVer manifest is written if either staged service fails verification', async () => {
  const mocks = releaseMocks(name => name.endsWith('frontend'));
  await assert.rejects(assembleRelease('2.13.0', releaseEnv, mocks.options));
  assert.equal(mocks.writes.length, 0);
});

test('release assembly uses immutable staged digests and never writes latest', async () => {
  const mocks = releaseMocks();
  await assembleRelease('2.13.0', releaseEnv, mocks.options);
  assert.equal(mocks.writes.length, 2);
  for (const args of mocks.writes) {
    assert.match(args[1], /:2\.13\.0$/);
    assert.match(args[2], /@sha256:[a-f0-9]{64}$/);
    assert.match(args[3], /@sha256:[a-f0-9]{64}$/);
  }
});

test('neither latest moves if verification of one published version fails', async () => {
  const mocks = releaseMocks(name => name.endsWith('frontend'));
  await assert.rejects(promoteRelease('2.13.0', releaseEnv, mocks.options));
  assert.equal(mocks.writes.length, 0);
});

test('promotion verifies both latest tags after writing by immutable digest', async () => {
  const mocks = releaseMocks();
  await promoteRelease('2.13.0', releaseEnv, mocks.options);
  assert.equal(mocks.writes.length, 2);
  assert.equal(mocks.reads.filter(item => item.endsWith(':latest')).length, 2);
  for (const args of mocks.writes) assert.match(args[2], /@sha256:[a-f0-9]{64}$/);
});

test('failed registry write stops release assembly and promotion', async () => {
  for (const operation of [assembleRelease, promoteRelease]) {
    const mocks = releaseMocks();
    let calls = 0;
    mocks.options.createManifest = () => { calls++; throw new Error('Registry unavailable'); };
    await assert.rejects(operation('2.13.0', releaseEnv, mocks.options));
    assert.equal(calls, 1);
  }
});

test('failure of the second registry write is propagated instead of claiming atomic success', async () => {
  for (const operation of [assembleRelease, promoteRelease]) {
    const mocks = releaseMocks();
    let calls = 0;
    mocks.options.createManifest = () => { if (++calls === 2) throw new Error('Second write failed'); };
    await assert.rejects(operation('2.13.0', releaseEnv, mocks.options), /Second write failed/);
    assert.equal(calls, 2);
  }
});

test('badges change only their marker lines and preserve the current README blob SHA', () => {
  const content = '# Conteúdo atualizado\nOutra alteração já mergeada.\nold <!-- COVERAGE_LINES_BADGE -->\nold <!-- COVERAGE_BRANCHES_BADGE -->\nFim.\n';
  const original = { sha: 'c'.repeat(40), encoding: 'base64', content: Buffer.from(content).toString('base64') };
  const payload = badgePayload(original, '95', '81');
  assert.equal(payload.sha, original.sha);
  assert.equal(Buffer.from(payload.content, 'base64').toString('utf8'), content
    .replace('old <!-- COVERAGE_LINES_BADGE -->',
      '![Coverage lines](https://img.shields.io/badge/coverage--lines-95%25-blue) <!-- COVERAGE_LINES_BADGE -->')
    .replace('old <!-- COVERAGE_BRANCHES_BADGE -->',
      '![Coverage branches](https://img.shields.io/badge/coverage--branches-81%25-blue) <!-- COVERAGE_BRANCHES_BADGE -->'));
  assert.throws(() => badgePayload(original, '101', '81'));
  assert.throws(() => badgePayload(original, '95', '81.1'));
  for (const markers of [content.replace('<!-- COVERAGE_LINES_BADGE -->', ''), content + 'old <!-- COVERAGE_LINES_BADGE -->\n']) {
    assert.throws(() => badgePayload({ ...original, content: Buffer.from(markers).toString('base64') }, '95', '81'));
  }
});

test('release please uses an existing numeric version and opens the release PR without publishing it', () => {
  const root = path.join(__dirname, '../..');
  const config = JSON.parse(fs.readFileSync(path.join(root, 'release-please-config.json'), 'utf8'));
  const manifest = JSON.parse(fs.readFileSync(path.join(root, '.release-please-manifest.json'), 'utf8'));
  assert.match(manifest['.'], /^[0-9]+[.][0-9]+[.][0-9]+$/);
  assert.match(config['bootstrap-sha'], /^[a-f0-9]{40}$/);
  assert.equal(config.packages['.']['include-v-in-tag'], false);
  assert.equal(config.packages['.']['release-type'], 'simple');

  const proposal = fs.readFileSync(path.join(root, '.github/workflows/release-please.yml'), 'utf8');
  assert.match(proposal, /skip-github-release: true/);
  assert.match(proposal, /target-branch: main/);
  assert.match(proposal, /steps[.]version[.]outputs[.]published == 'true'/);

  const changelog = fs.readFileSync(path.join(root, 'CHANGELOG.md'), 'utf8');
  const escapedVersion = manifest['.'].replaceAll('.', '[.]');
  assert.match(changelog, new RegExp('^## \\[' + escapedVersion + '\\]', 'm'));
});

test('promotion requires both builders and deployment additionally requires manual opt-in', () => {
  const workflow = fs.readFileSync(path.join(__dirname, '../../.github/workflows/production.yml'), 'utf8').replace(/\r\n/g, '\n');
  const joint = workflow.split('  release-creation:\n')[1];
  assert.match(joint, /needs: \[quality, tag-creation, backend-docker, frontend-docker\]/);
  const badge = joint.split('      - name: Upload Code Coverage Badge from the current README snapshot\n')[1]
    .split('\n      - name:')[0];
  assert.doesNotMatch(joint.replace(badge, ''), /always\(\)|continue-on-error/);
  const builders = workflow.split('  backend-docker:\n')[1].split('  release-creation:\n')[0];
  assert.doesNotMatch(builders, /PORTAINER_WEBHOOK|imagetools create|:latest/);
  assert.equal((workflow.match(/ref: \$\{\{ github.sha \}\}/g) || []).length, 4);
  assert.match(joint, /skip-github-pull-request: true/);
  assert.ok(joint.indexOf('assemble-release') < joint.indexOf('Publish the GitHub release'));
  assert.ok(joint.indexOf('assemble-release') < joint.indexOf('promote-release'));
  assert.ok(joint.indexOf('verify-release-source') < joint.indexOf('promote-release'));
  assert.ok(joint.indexOf('promote-release') < joint.indexOf('PORTAINER_WEBHOOK_BACKEND'));
  assert.match(joint, /curl --fail .*--proto '=https'.*-X POST "\$PORTAINER_WEBHOOK_BACKEND"/);
  assert.match(joint, /curl --fail .*--proto '=https'.*-X POST "\$PORTAINER_WEBHOOK_FRONTEND"/);
  assert.doesNotMatch(joint, /curl[^\n]*\s-k\s/);
  const deploy = workflow.split('\n  deploy:\n')[1];
  assert.match(deploy, /verify-published "\$image" latest/);
  assert.match(deploy, /github.event_name == 'workflow_dispatch' && inputs.deploy/);
  assert.match(deploy, /environment: production/);
  assert.doesNotMatch(joint.split('  deploy:\n')[0], /PORTAINER_WEBHOOK/);
  assert.match(workflow, /deploy:\n\s+description:[\s\S]*?default: false/);
});

test('only the administrative badge failure is non-blocking; release and webhook failures remain blocking', () => {
  const workflow = fs.readFileSync(path.join(__dirname, '../../.github/workflows/production.yml'), 'utf8').replace(/\r\n/g, '\n');
  const joint = workflow.split('  release-creation:\n')[1];
  const badge = joint.split('      - name: Upload Code Coverage Badge from the current README snapshot\n')[1]
    .split('\n      - name:')[0];
  assert.match(badge, /^        continue-on-error: true$/m);
  assert.equal((workflow.match(/continue-on-error:/g) || []).length, 1);
  assert.doesNotMatch(joint.replace(badge, ''), /always\(\)|continue-on-error/);
  assert.match(badge, /node scripts\/badge-pull-request.cjs/);
  assert.match(badge, /GITHUB_TOKEN: \$\{\{ steps.app-token.outputs.token \}\}/);
  assert.match(badge, /COVERAGE_LINES: \$\{\{ needs.quality.outputs.coverage_lines \}\}/);
  assert.match(badge, /COVERAGE_BRANCHES: \$\{\{ needs.quality.outputs.coverage_branches \}\}/);
  assert.doesNotMatch(badge, /gh api --method PUT/);
  assert.ok(joint.indexOf('promote-release') < joint.indexOf('Upload Code Coverage Badge'));
  assert.ok(joint.indexOf('Upload Code Coverage Badge') < joint.indexOf('PORTAINER_WEBHOOK_BACKEND'));
});
