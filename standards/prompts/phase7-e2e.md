# Phase 7 playbook: end-to-end verify

Load: `skills/e2e-tester.md`, `03-sprints.md`, `05-review.md`, active constitution.

## Automated

Run project build and test commands; capture exit codes and concise failure excerpts.

## Manual checklist

Map each acceptance criterion in `01-spec.md` to pass/fail/not run with notes.

## Write `07-e2e-report.md`

Use e2e-tester report shape. List blocking issues separately.

If any blocking issue: set `state.json` `e2eStatus`: `failed` else `passed`.

**Model:** grok-4.7.