# AI usage (Dev Hub)

Company security policy comes first. This adds rules for Mission Control agents and MCP tools.

## Data

- No secrets, tokens, connection strings, or production PII in prompts, specs, or agent-readable
  files. Use placeholders and Key Vault references in config.
- Every clone includes Secret Guard in `.github/hooks/`; do not disable. Fake test values only
  via reviewed allow patterns.
- If a secret appeared in chat, treat as exposed: rotate and report.
- Use approved Dev Hub models and hosts only; do not send code to unapproved external services.

## Accountability

- AI output is a draft; the developer owns every merged line.
- Review diffs before commit; use buddy skill to explain anything unclear.
- Record unsettled choices in `.dev-hub/phases/decisions.md`.
- Never trust "tests passed" without local or CI output.

## Agent limits

- **Allowed:** read workspace; edit on feature branch; run build, test, lint, format when scripted.
- **Approve first:** package install, deletes, git history changes, broad network access.
- **Never:** push, merge, open/approve PRs, deploy, or change cloud resources via agent.
- MCP tools stay within workspace and standards roots unless explicitly extended in review.

## Supply chain

- Stable package versions; new dependencies need decision log + tier rules.
- New skills or MCP capabilities change through dev-hub standards review, not ad hoc in workspaces.