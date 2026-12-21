#!/usr/bin/env node
// Copilot agent hook: keeps secrets out of prompts, files, and tool output.
// Usage: node .github/hooks/secret-guard.cjs <prompt|pre-tool-use|post-tool-use>
// Reads the event JSON on stdin and writes one JSON object on stdout.
'use strict';

const fs = require('node:fs');
const path = require('node:path');

// Public, well-known values that are not secrets.
const BUILT_IN_ALLOW = [
  // Azurite / Azure Storage Emulator development account key.
  new RegExp(
    '^AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/' +
      'K1SZFPTOtr/KBHBeksoGMGw==$'
  ),
];

const PLACEHOLDER = new RegExp(
  '^(@Microsoft\\.KeyVault\\(|\\$\\{|\\$\\(|#\\{|\\{\\{|<|%|__)' +
    '|example|placeholder|changeme|your[-_]|x{4,}|\\*{3,}',
  'i'
);

const SECRET_NAME = '(?:password|passwd|secret|api[_-]?key|access[_-]?key|token)';
const ENTRA_CHARS = '[A-Za-z0-9_~.-]';

// group: the capture group holding the secret value (0 = the whole match).
const RULES = [
  { id: 'private-key', re: /-----BEGIN (?:[A-Z]+ )*PRIVATE KEY-----/g },
  { id: 'azure-account-key', re: /AccountKey=[A-Za-z0-9+/]{80,}={0,2}/g },
  { id: 'azure-shared-access-key', re: /SharedAccessKey=[A-Za-z0-9+/]{40,}={0,2}/g },
  { id: 'azure-sas-signature', re: /[?&]sig=[A-Za-z0-9%+/]{30,}/g },
  {
    id: 'entra-client-secret',
    re: new RegExp(
      `\\b${ENTRA_CHARS}{3}\\dQ~${ENTRA_CHARS}{31,34}(?!${ENTRA_CHARS})`,
      'g'
    ),
  },
  {
    id: 'azure-devops-pat',
    re: /\b(?=[A-Za-z0-9]{84}\b)[A-Za-z0-9]{40,80}AZDO[A-Za-z0-9]*\b/g,
  },
  { id: 'github-token', re: /\b(?:gh[pousr]_[A-Za-z0-9]{36,}|github_pat_\w{60,})\b/g },
  { id: 'aws-access-key', re: /\b(?:AKIA|ASIA)[0-9A-Z]{16}\b/g },
  { id: 'google-api-key', re: /\bAIza[0-9A-Za-z_-]{35}\b/g },
  { id: 'slack-token', re: /\bxox[abprs]-[A-Za-z0-9-]{10,}/g },
  { id: 'jwt', re: /\beyJ[\w-]{10,}\.eyJ[\w-]{10,}\.[\w-]{10,}/g },
  {
    id: 'connection-string-password',
    re: /\b(?:Password|Pwd)\s*=\s*([^;'"\s]{4,})/gi,
    group: 1,
    placeholderCheck: true,
  },
  {
    id: 'secret-assignment',
    re: new RegExp(
      `["']?[\\w.-]*${SECRET_NAME}["']?\\s*[:=]\\s*["']([^"'\\s]{8,})["']`,
      'gi'
    ),
    group: 1,
    placeholderCheck: true,
    // Requires a digit and a letter, or 16+ characters, to skip names like "Db:Password".
    looksRandom: true,
  },
  {
    // .env, YAML, and .properties style: NAME=value or NAME: value with no quotes.
    id: 'secret-assignment-unquoted',
    re: new RegExp(
      `^[ \\t-]*[\\w.-]*${SECRET_NAME}[\\w.-]*[ \\t]*[:=][ \\t]*([^\\s"'#;,(){}<>$]{12,})[ \\t]*$`,
      'gim'
    ),
    group: 1,
    placeholderCheck: true,
    strictRandom: true,
  },
];

// Config files that normally hold settings; their contents are scanned before the agent reads them.
const CONFIG_FILES = [
  /^appsettings(?:\..+)?\.json$/i,
  /^launchSettings\.json$/i,
  /^(?:web|app)(?:\..+)?\.config$/i,
  /\.(?:ya?ml|properties|tfvars|ini|toml|conf|config)$/i,
  /^(?:host|config|settings)\.json$/i,
];
const MAX_SCAN_BYTES = 2 * 1024 * 1024;

const SENSITIVE_FILES = [
  /^local\.settings\.json$/i,
  /^appsettings\.local\.json$/i,
  /^secrets\.json$/i,
  /^\.env(?!\.(?:example|sample|template)$)(?:\..+)?$/i,
  /\.(?:pfx|p12|pem|key|jks|keystore|publishsettings)$/i,
  /^id_(?:rsa|dsa|ecdsa|ed25519)$/i,
];

const AZ_SECRET_VERBS = [
  'keys\\s+list', 'list-keys', 'show-connection-string', 'list-connection-strings',
  'list-publishing-profiles', 'credential\\s+reset', 'appsettings\\s+list',
  'secret\\s+(?:show|download)',
];

const SECRET_COMMANDS = [
  new RegExp(`\\baz\\b.*\\b(?:${AZ_SECRET_VERBS.join('|')})\\b`, 'i'),
  /\bfunc\s+azure\s+functionapp\s+fetch-app-settings\b/i,
  /\bdotnet\s+user-secrets\s+list\b/i,
  /\bGet-Az(?:KeyVaultSecret|StorageAccountKey|CosmosDBAccountKey)\b/i,
  /\bprintenv\b/,
  /\b(?:Get-ChildItem|gci|dir|ls)\s+env:/i,
];

const WRITE_TOOLS = new Set([
  'create', 'edit', 'write', 'multi_edit', 'str_replace_editor', 'apply_patch',
  'create_file', 'replace_string_in_file', 'multi_replace_string_in_file',
  'insert_edit_into_file', 'edit_notebook_file',
]);

const PATH_KEYS = /^(?:path|paths|filePath|file_path|filePaths|file|uri|target)$/i;
const OLD_TEXT_KEYS = /^(?:old_str|oldString|old_string|oldText)$/i;
const COMMAND_KEYS = /^(?:command|cmd|script)$/i;
const GUARD_PATHS = /(?:^|[^\w.])\.github[\\/](?:hooks[\\/]|copilot[\\/]settings)/i;

function loadAllowList(cwd) {
  const root = cwd || process.cwd();
  const file = path.join(root, '.github', 'hooks', 'secret-guard.allow.json');
  if (!fs.existsSync(file)) return [];
  const { allow = [] } = JSON.parse(fs.readFileSync(file, 'utf8'));
  return allow.map((pattern) => new RegExp(pattern));
}

function isPlaceholder(value) {
  return PLACEHOLDER.test(value) || /^(.)\1+$/.test(value);
}

function looksRandom(value) {
  return (/\d/.test(value) && /[A-Za-z]/.test(value)) || value.length >= 16;
}

function findSecrets(text, allow = []) {
  const findings = [];
  if (typeof text !== 'string' || text.length === 0) return findings;
  const allowList = [...BUILT_IN_ALLOW, ...allow];
  for (const rule of RULES) {
    for (const match of text.matchAll(rule.re)) {
      const value = match[rule.group ?? 0];
      if (rule.placeholderCheck && isPlaceholder(value)) continue;
      if (rule.looksRandom && !looksRandom(value)) continue;
      if (rule.strictRandom && !(/\d/.test(value) && /[A-Za-z]/.test(value))) continue;
      if (allowList.some((re) => re.test(value) || re.test(match[0]))) continue;
      const start = match.index + match[0].lastIndexOf(value);
      findings.push({ rule: rule.id, start, end: start + value.length });
    }
  }
  return findings;
}

function redact(text, findings) {
  const ordered = [...findings].sort((a, b) => b.start - a.start);
  let result = text;
  let lastStart = Infinity;
  for (const f of ordered) {
    if (f.end > lastStart) continue;
    result = `${result.slice(0, f.start)}[REDACTED:${f.rule}]${result.slice(f.end)}`;
    lastStart = f.start;
  }
  return result;
}

function ruleList(findings) {
  return [...new Set(findings.map((f) => f.rule))].join(', ');
}

function parseArgs(args) {
  if (typeof args !== 'string') return args ?? {};
  try {
    return JSON.parse(args);
  } catch {
    return { command: args };
  }
}

// Collects paths, commands, and new text from tool arguments; skips text being replaced.
function collect(value, key, out) {
  if (typeof value === 'string') {
    if (key && PATH_KEYS.test(key)) out.paths.push(value);
    else if (!(key && OLD_TEXT_KEYS.test(key))) out.texts.push(value);
    if (key && COMMAND_KEYS.test(key)) out.commands.push(value);
  } else if (Array.isArray(value)) {
    for (const item of value) collect(item, key, out);
  } else if (value && typeof value === 'object') {
    for (const [k, v] of Object.entries(value)) collect(v, k, out);
  }
  return out;
}

// Paths named in an apply_patch body, e.g. "*** Update File: src/app.json".
function patchTargets(texts) {
  return texts.flatMap((t) =>
    [...t.matchAll(/^\*\*\* (?:Add|Update|Delete) File: (.+)$/gm)].map((m) => m[1].trim())
  );
}

function isSensitiveFile(filePath) {
  const name = String(filePath).split(/[\\/]/).pop();
  return SENSITIVE_FILES.some((re) => re.test(name));
}

function commandTokens(command) {
  return command.split(/[\s'"`|;&<>(),=]+/).filter(Boolean);
}

function mentionsSensitiveFile(command) {
  return commandTokens(command).some(isSensitiveFile);
}

function isConfigFile(filePath) {
  const name = String(filePath).split(/[\\/]/).pop();
  return CONFIG_FILES.some((re) => re.test(name));
}

// True when a config file on disk contains a secret, so the agent must not read it.
function fileHoldsSecret(filePath, cwd, allow) {
  try {
    const full = path.resolve(cwd || process.cwd(), filePath);
    const stat = fs.statSync(full);
    if (!stat.isFile()) return false;
    // Too large to scan reliably: treat as unsafe.
    if (stat.size > MAX_SCAN_BYTES) return true;
    return findSecrets(fs.readFileSync(full, 'utf8'), allow).length > 0;
  } catch {
    return false;
  }
}

const SECRET_FILE_REASON =
  'this config file contains what looks like a secret, so it is not shared with the AI. ' +
  'Ask the developer for the setting names you need, never the values. ' +
  'Move the secret to Key Vault or user-secrets.';

function deny(reason) {
  return {
    permissionDecision: 'deny',
    permissionDecisionReason: `secret-guard: ${reason}`,
  };
}

function preToolUse(event, allow = []) {
  const cwd = event.cwd;
  const toolName = String(event.toolName ?? event.tool_name ?? '');
  const args = parseArgs(event.toolArgs ?? event.tool_input);
  const found = collect(args, null, { paths: [], texts: [], commands: [] });
  const { paths, texts, commands } = found;
  const patched = patchTargets(texts);
  const isWrite = WRITE_TOOLS.has(toolName) || patched.length > 0;

  if (isWrite && [...paths, ...patched].some((p) => GUARD_PATHS.test(p))) {
    return deny(
      'the agent cannot change hook or Copilot settings files. ' +
        'Ask the developer to make this change by hand.'
    );
  }
  if (texts.some((t) => /\bdisableAllHooks\b/.test(t))) {
    return deny('the agent cannot disable hooks.');
  }
  if (!isWrite && paths.some(isSensitiveFile)) {
    return deny(
      'this file holds local secrets and is not shared with the AI. Ask the developer ' +
        'for the setting names you need, never the values.'
    );
  }
  if (!isWrite && paths.some((p) => isConfigFile(p) && fileHoldsSecret(p, cwd, allow))) {
    return deny(SECRET_FILE_REASON);
  }
  for (const command of commands) {
    if (!isWrite && commandTokens(command).some((t) => isConfigFile(t) && fileHoldsSecret(t, cwd, allow))) {
      return deny(SECRET_FILE_REASON);
    }
    if (SECRET_COMMANDS.some((re) => re.test(command))) {
      return deny(
        'this command prints secrets or keys. Use Key Vault references and managed ' +
          'identity instead, or ask the developer to run it outside the AI session.'
      );
    }
    if (mentionsSensitiveFile(command)) {
      return deny('this command touches a local secrets file, which the AI cannot see.');
    }
    if (GUARD_PATHS.test(command)) {
      return deny('the agent cannot run commands on hook or Copilot settings files.');
    }
  }
  const findings = texts.flatMap((t) => findSecrets(t, allow));
  if (findings.length > 0) {
    return deny(
      `the content looks like it contains a secret (${ruleList(findings)}). ` +
        'Never write secrets into files or commands. Use a Key Vault reference, ' +
        'managed identity, or a placeholder such as <set-in-local-settings>.'
    );
  }
  return {};
}

function postToolUse(event, allow = []) {
  const result = event.toolResult ?? event.tool_result;
  const text = result?.textResultForLlm ?? result?.text_result_for_llm;
  const findings = findSecrets(text, allow);
  if (findings.length === 0) return {};
  return {
    modifiedResult: { resultType: 'success', textResultForLlm: redact(text, findings) },
    additionalContext:
      `secret-guard redacted ${findings.length} secret(s) (${ruleList(findings)}) from ` +
      'this tool output. Do not try to recover, print, or repeat them.',
  };
}

function promptTransformed(event, allow = []) {
  const text = event.transformedPrompt ?? event.transformed_prompt;
  const findings = findSecrets(text, allow);
  if (findings.length === 0) return {};
  process.stderr.write(`secret-guard: redacted ${ruleList(findings)} from the prompt\n`);
  return { modifiedTransformedPrompt: redact(text, findings) };
}

const HANDLERS = {
  prompt: promptTransformed,
  'pre-tool-use': preToolUse,
  'post-tool-use': postToolUse,
};

function main() {
  const mode = process.argv[2];
  const handler = HANDLERS[mode];
  if (!handler) {
    process.stderr.write(`secret-guard: unknown mode "${mode}"\n`);
    process.exit(2);
  }
  try {
    const event = JSON.parse(fs.readFileSync(0, 'utf8') || '{}');
    const allow = loadAllowList(event.cwd);
    process.stdout.write(JSON.stringify(handler(event, allow)));
  } catch (error) {
    // Exit 2 denies the tool call for pre-tool-use (fail closed); other events continue.
    process.stderr.write(`secret-guard: ${error.message}\n`);
    process.exit(2);
  }
}

if (require.main === module) main();

module.exports = { findSecrets, redact, preToolUse, postToolUse, promptTransformed };
