# Migration provenance: TexasRoadhouse.AI.Guidance → Dev Hub standards

Phase A (distilled copy). Source repo path: `../TexasRoadhouse.AI.Guidance/` (sibling of
`dev-hub`).

## Constitutions

| Source | Destination | Notes |
| --- | --- | --- |
| `constitutions/aspnet-api/constitution.md` | `constitutions/aspnet-minimal-api.md` | Controllers CQRS stripped; minimal APIs + STACK |
| `constitutions/angular/constitution.md` | `constitutions/angular-signals.md` | PrimeNG/NgRx/zoneless dropped; STACK signals |
| `constitutions/dotnet/constitution.md` | `constitutions/dotnet-service.md` | TR messaging/CQRS dropped; MCP section added |
| `constitutions/bicep`, `function-app`, `ionic`, `sql-database` | — | Deferred v1 |

## Skills

| Source | Destination |
| --- | --- |
| `agents/researcher.agent.md` | `skills/researcher.md` |
| `agents/coach.agent.md` | `skills/buddy.md` |
| `agents/reviewer.agent.md` | `skills/reviewer.md` |
| `agents/tester.agent.md` + `prompts/pre-pr-review.md` | `skills/e2e-tester.md` |

## Governance

| Source | Destination |
| --- | --- |
| `docs/decision-guide.md` | `governance/decision-guide.md` |
| `docs/ai-usage-policy.md` | `governance/ai-usage.md` |
| `docs/team-roles.md` (tiers) | `governance/work-tiers.md` |

## Prompt playbooks

| Source | Destination |
| --- | --- |
| `prompts/speckit-clarify.md` | `prompts/phase1-research.md` |
| `prompts/project-roadmap.md`, `angular/speckit-plan.md` (structure) | `prompts/phase3-sprints.md` |
| `prompts/plan-review-packet.md` | `prompts/phase5-review.md` |
| `prompts/pre-pr-review.md` | `prompts/phase7-e2e.md`, `phase8-release.md` |

## Templates

| Source | Destination |
| --- | --- |
| `templates/spec-kit/decisions.md` | `templates/decisions.template.md` |
| — | `templates/01-spec.template.md` (Dev Hub native) |
| — | `templates/02-checklist.schema.json` (Dev Hub native) |

## Hooks (byte copy, not under standards/)

| Source | Destination |
| --- | --- |
| `hooks/secret-guard.json` | `.github/hooks/secret-guard.json` |
| `hooks/secret-guard.cjs` | `.github/hooks/secret-guard.cjs` |
| `hooks/tests/secret-guard.test.cjs` | `.github/hooks/tests/secret-guard.test.cjs` |

## Explicitly not migrated

`mcp/**`, `instructions/**/copilot-instructions.md`, `prompts/**/copy-*.md`, `speckit-adopt.md`,
`speckit-update.md`, `skills/**/skills.md`, `agents/speckit-executor.agent.md`,
`agents/builder.agent.md`, `docs/export/**`, per approved plan.