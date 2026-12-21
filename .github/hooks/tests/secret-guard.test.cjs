// Run with: node --test .github/hooks/tests/secret-guard.test.cjs
// Fake secrets are assembled at runtime so this file never contains a literal secret.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const { spawnSync } = require('node:child_process');
const path = require('node:path');

const SCRIPT = path.join(__dirname, '..', 'secret-guard.cjs');

const fake = {
  storageKey: 'AccountKey=' + 'Q'.repeat(20) + 'a1B2c3D4e5'.repeat(6) + 'Zz' + '==',
  entraSecret: 'abc' + '8Q~' + 'k7Rt2mPq9Xz4Lw8Vn3Bc6Hd1Fj5Gs0Ay2',
  githubToken: 'ghp' + '_' + 'A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6Q7r8',
  sqlPassword: 'Server=tcp:db;Database=Orders;User ID=app;Pass' + 'word=S3cure!Pass42;',
  apiKeyJson: '"PaymentApiKey": "' + 'live' + '_9f8e7d6c5b4a3210"',
};

function run(mode, event) {
  const result = spawnSync(process.execPath, [SCRIPT, mode], {
    input: JSON.stringify({ cwd: __dirname, ...event }),
    encoding: 'utf8',
  });
  const output = result.stdout ? JSON.parse(result.stdout) : null;
  return { status: result.status, output };
}

test('redacts secrets from a prompt', () => {
  const prompt = `Why does this fail? ${fake.sqlPassword}`;
  const { output } = run('prompt', { prompt, transformedPrompt: prompt });
  const redacted = output.modifiedTransformedPrompt;
  assert.match(redacted, /\[REDACTED:connection-string-password\]/);
  assert.doesNotMatch(redacted, /S3cure/);
});

test('leaves a clean prompt unchanged', () => {
  const prompt = 'Add an endpoint that returns open orders. Password=<from-key-vault>';
  assert.deepEqual(run('prompt', { prompt, transformedPrompt: prompt }).output, {});
});

test('denies writing a secret into a file', () => {
  for (const secret of Object.values(fake)) {
    const { output } = run('pre-tool-use', {
      toolName: 'create',
      toolArgs: { path: 'src/appsettings.json', file_text: `{ ${secret} }` },
    });
    assert.equal(output.permissionDecision, 'deny', secret.slice(0, 12));
  }
});

test('allows an edit that removes an existing secret', () => {
  const { output } = run('pre-tool-use', {
    toolName: 'edit',
    toolArgs: {
      path: 'src/app.json',
      old_str: fake.storageKey,
      new_str: 'UseManagedIdentity',
    },
  });
  assert.deepEqual(output, {});
});

test('allows placeholders, Key Vault references, and the Azurite key', () => {
  const azurite =
    'AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/' +
    'K1SZFPTOtr/KBHBeksoGMGw==';
  const text = [
    '"Password": "@Microsoft.KeyVault(SecretUri=https://kv.vault.azure.net/secrets/db)"',
    '"ApiKey": "<set-in-local-settings>"',
    'Password=#{SqlPassword}#',
    'const string PasswordKey = "Db:Password";',
    azurite,
  ].join('\n');
  const { output } = run('pre-tool-use', {
    toolName: 'create',
    toolArgs: { path: 'src/app.json', file_text: text },
  });
  assert.deepEqual(output, {});
});

test('denies reading a local secrets file but allows creating one', () => {
  const read = run('pre-tool-use', {
    toolName: 'view',
    toolArgs: { path: 'local.settings.json' },
  });
  assert.equal(read.output.permissionDecision, 'deny');
  const create = run('pre-tool-use', {
    toolName: 'create',
    toolArgs: {
      path: 'local.settings.json',
      file_text: '{ "Values": { "Db": "<set-me>" } }',
    },
  });
  assert.deepEqual(create.output, {});
});

test('denies shell commands that print secrets or read secret files', () => {
  const commands = [
    'az storage account keys list -n storders',
    'az keyvault secret show --vault-name kv --name Db',
    'dotnet user-secrets list',
    'cat .env',
    'type src\\Api\\appsettings.local.json',
  ];
  for (const command of commands) {
    const { output } = run('pre-tool-use', { toolName: 'bash', toolArgs: { command } });
    assert.equal(output.permissionDecision, 'deny', command);
  }
});

test('allows ordinary commands and example env files', () => {
  for (const command of ['dotnet build', 'cat .env.example', 'npm test']) {
    const { output } = run('pre-tool-use', { toolName: 'bash', toolArgs: { command } });
    assert.deepEqual(output, {}, command);
  }
});

test('denies changes to the hook itself and disabling hooks', () => {
  const edit = run('pre-tool-use', {
    toolName: 'edit',
    toolArgs: { path: '.github/hooks/secret-guard.json', old_str: 'a', new_str: 'b' },
  });
  assert.equal(edit.output.permissionDecision, 'deny');
  const shell = run('pre-tool-use', {
    toolName: 'bash',
    toolArgs: { command: 'rm .github/hooks/secret-guard.cjs' },
  });
  assert.equal(shell.output.permissionDecision, 'deny');
  const disable = run('pre-tool-use', {
    toolName: 'create',
    toolArgs: { path: 'notes.json', file_text: '{ "disableAllHooks": true }' },
  });
  assert.equal(disable.output.permissionDecision, 'deny');
});

test('accepts tool arguments sent as a JSON string', () => {
  const { output } = run('pre-tool-use', {
    toolName: 'create',
    toolArgs: JSON.stringify({ path: 'a.txt', file_text: fake.githubToken }),
  });
  assert.equal(output.permissionDecision, 'deny');
});

test('redacts secrets from tool output', () => {
  const text = `Connection: ${fake.storageKey};EndpointSuffix=core.windows.net`;
  const { output } = run('post-tool-use', {
    toolName: 'view',
    toolResult: { resultType: 'success', textResultForLlm: text },
  });
  assert.match(output.modifiedResult.textResultForLlm, /\[REDACTED:azure-account-key\]/);
  assert.match(output.modifiedResult.textResultForLlm, /EndpointSuffix/);
  assert.match(output.additionalContext, /redacted 1 secret/);
});

test('fails closed on malformed input', () => {
  const result = spawnSync(process.execPath, [SCRIPT, 'pre-tool-use'], {
    input: '{not json',
    encoding: 'utf8',
  });
  assert.equal(result.status, 2);
});

test('denies reading a config file whose contents hold a secret', () => {
  const fs = require('node:fs');
  const os = require('node:os');
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'sg-'));
  fs.writeFileSync(path.join(dir, 'appsettings.json'), `{ ${fake.apiKeyJson} }`);
  fs.writeFileSync(path.join(dir, 'clean.yml'), 'name: demo\n');
  fs.writeFileSync(path.join(dir, 'app.yml'), 'db_password: ' + 'Zq8' + 'x'.repeat(2) + 'Lm4Pw9Rt2\n');
  const read = (file, tool = 'view', key = 'path') =>
    run('pre-tool-use', { cwd: dir, toolName: tool, toolArgs: { [key]: file } }).output;
  assert.equal(read('appsettings.json').permissionDecision, 'deny');
  assert.equal(read('app.yml').permissionDecision, 'deny');
  assert.deepEqual(read('clean.yml'), {});
  const cat = run('pre-tool-use', { cwd: dir, toolName: 'bash', toolArgs: { command: 'cat appsettings.json' } });
  assert.equal(cat.output.permissionDecision, 'deny');
  fs.rmSync(dir, { recursive: true });
});
