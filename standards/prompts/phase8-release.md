# Phase 8 playbook: prepare release

Load: `07-e2e-report.md`, git diff, `01-spec.md`, `skills/e2e-tester.md` (questions for human).

## README

Add or update a short section: what changed, how to run, config notes. No marketing fluff.

## Write `08-pr-tldr.md`

Sections:

- **TL;DR** (3 lines max)
- **Risk:** Low | Medium | High + why
- **Files changed** (grouped)
- **Validation** (commands + results from Phase 7)
- **Review notes** (inline comments for PR: file:line + note)
- **Explain your change** (leave blank for human)

## Git

Stage intended files only (`git add`); no commit, push, or PR creation.

**Model:** composer-2.5 (non-fast).