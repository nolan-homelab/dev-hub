# Decision guide

Never accept an option you cannot explain. "The model recommended it" is not a reason.

## Five steps (stop at first match)

1. **Rule:** Active constitution + STACK.md + `skills/README.md` → follow; note which rule.
2. **Business:** Behavior, scope, wording, retention, user-visible edge cases → product owner;
   mark `[NEEDS CLARIFICATION]`; no AI default.
3. **Always escalate:** Security, secrets, exposure; new package/SDK/service/MCP/skill; API or
   contract breaks; schema/migration/deletion; new infra or cost; constitution deviation;
   prerelease versions; new cross-cutting pattern → architect → `escalated`.
4. **Precedent:** Codebase already does it → follow; cite file.
5. **Explainable + reversible:** You decide; log in `decisions.md` with confidence; else buddy,
   then architect.

## Red flags

Prerelease packages; new library for built-in framework features; disabled analyzers; swallowed
errors; skipped tests or validation; out-of-scope edits; APIs not in official docs; no citation;
contradicts STACK or constitution.

## Decision log fields

`decided by`: developer | buddy | architect | product owner  
`confidence`: high | medium | low  
`status`: decided | assumed | escalated | answered  

Low confidence: buddy reviews before plan lock. Never `assume` always-escalate items.

## Buddy skill

Use `skills/buddy.md` when unsure which step applies. End with who decides.

## Work tiers

See [work-tiers.md](./work-tiers.md). Tier 3 items are always escalate.