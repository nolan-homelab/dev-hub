# Dev Hub standards library

Central rules, skills, and phase playbooks for Mission Control and `Hub.McpServer`. This tree
Single source for agent rules: load artifacts from here and write feature state under
`<workspace>/.dev-hub/phases/`.

## Layout

| Path | Purpose |
| --- | --- |
| [STACK.md](./STACK.md) | Non-negotiable stack for all Dev Hub code |
| [model-routing.md](./model-routing.md) | Grok vs Composer recommendations by phase |
| [constitutions/](./constitutions/) | Pick one constitution per feature (`manifest.json`) |
| [skills/](./skills/) | Researcher, buddy, reviewer, e2e-tester roles |
| [governance/](./governance/) | Decision guide, AI usage limits, work tiers |
| [prompts/](./prompts/) | Phase playbooks MCP tools inject into the agent |
| [templates/](./templates/) | Spec, decisions, checklist JSON schema |
| [provenance/MIGRATION.md](./provenance/MIGRATION.md) | Source mapping from TexasRoadhouse.AI.Guidance |

## Eight-phase artifact contract

Each workspace feature stores state in `.dev-hub/phases/`:

| File | Produced by |
| --- | --- |
| `01-spec.md` | Phase 1 research |
| `02-checklist.json` | Phase 2 optimize and stage |
| `03-sprints.md` | Phase 3 plan sprints |
| `05-review.md` | Phase 5 review plan and scaffold |
| `07-e2e-report.md` | Phase 7 end-to-end verify |
| `08-pr-tldr.md` | Phase 8 prepare release |

`state.json` tracks `constitutionId`, `branchName`, and sprint progress. Phase artifacts are
gitignored via `.dev-hub/` in the repo root `.gitignore`.

## Secret Guard

Hooks live in `.github/hooks/`. Verify after copy or update:

```bash
node --test .github/hooks/tests/secret-guard.test.cjs
```

## Provenance

Distilled from [TexasRoadhouse.AI.Guidance](https://github.com/) (sibling repo). See
[provenance/MIGRATION.md](./provenance/MIGRATION.md) for the exact file map.