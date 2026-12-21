# Phase 3 playbook: plan sprints

Load: `01-spec.md`, `02-checklist.json`, active constitution, STACK.md (reference only).

## Rules

- Vertical sprints 1–3 days each; no "all models" or "all CSS" layers.
- Sprint 1 includes setup only if greenfield; otherwise align to existing build commands.
- Order by dependency then user value.
- Each sprint: Goal, Tasks (checkboxes), Acceptance, Files touched (paths).

## Format `03-sprints.md`

```markdown
# Sprints: <feature>
## Sprint 1 — ...
### Tasks
- [ ] ...
### Acceptance
...
## Sprint 2 — ...
```

## Size guard

If more than 8 sprints or any sprint > 15 tasks, split feature in spec and re-run Phase 1–2.

Update `state.json` `activePhase`: 3.

**Model:** grok-4.7.