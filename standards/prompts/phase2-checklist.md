# Phase 2 playbook: optimize and stage

Load only: `01-spec.md`, `decisions.md`, `model-routing.md`, `templates/02-checklist.schema.json`.

## Audit spec

- Missing edge cases, error paths, auth, observability, rollback.
- Ambiguous acceptance criteria → list as `openQuestions`.
- Estimate context: line counts of artifacts + rough tokens (chars/4).

## Write `02-checklist.json`

Include:

- `loadOnly` per future phase (minimal file list).
- `recommendedModel` per phase (grok-4.7 vs composer-2.5).
- `edgeCasesAudited` (array).
- `estimatedTokens` (object).
- `stagingComplete`: true when ready for Phase 3.

## Token cuts

- Drop redundant narrative from spec if covered in decisions.
- Split oversized features if estimated Phase 6 context > 40k tokens.

**Model:** grok-4.7.