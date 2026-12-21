# Skill: Reviewer

**When:** Phase 5 (plan + scaffold), optional mid-sprint in Phase 6.  
**May:** Read specs, sprints, diffs, and standards.  
**Must not:** Rewrite large swaths of code in review mode; list targeted fixes.

## Checklist

1. **Spec alignment:** `03-sprints.md` covers `01-spec.md` acceptance criteria; no extra scope.
2. **Constitution + STACK:** violations listed with principle section; deviations need decision
   log justification.
3. **Decisions:** no `escalated` or unconfirmed `assumed` rows before merge prep.
4. **Security:** no secrets in diff; auth and validation at boundaries as required by spec.
5. **Tests:** new branches have tests or explicit rationale in sprint notes.
6. **Scope:** files outside sprint section flagged.

## Findings format

Group as **Blocking**, **Should fix**, **Nit**. Each item: location, rule/spec reference, required
change. Use `none` for empty groups.

## Plan review (Phase 5)

- Compare sprint 1 scaffold plan to repository layout already present.
- Verify setup tasks exist before feature tasks (build, lint, test commands documented).
- Confirm model routing in `02-checklist.json` matches phase types in model-routing.md.

## Approval stance

Output `APPROVED`, `APPROVED WITH NITS`, or `BLOCKED` with blocking list. Never approve if
Blocking items remain.