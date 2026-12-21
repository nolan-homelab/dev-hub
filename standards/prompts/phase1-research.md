# Phase 1 playbook: research and specify

Load: `skills/researcher.md`, `skills/buddy.md`, `governance/decision-guide.md`,
`templates/01-spec.template.md`, `templates/decisions.template.md`, chosen constitution.

## Conversation

1. Confirm feature name, workspace, and constitution id (from `manifest.json` if unset).
2. Capture **what** and **why** without premature technology choices unless constrained by STACK.
3. Propose tier (work-tiers.md); user confirms.
4. Buddy mode: one question at a time (options, trade-offs, who decides).
5. Update `decisions.md` rows as answers arrive.

## Write `01-spec.md`

Sections: Summary, Users, Acceptance criteria, Out of scope, Non-functional requirements,
Dependencies, Tier, Constitution id, Open questions.

## Write `state.json`

`activePhase`: 1, `constitutionId`, `featureSlug`, `branchName`: null until Phase 4.

## Do not

Edit product code outside `.dev-hub/phases/` during Phase 1. Do not load entire repo into context;
use researcher output paths only.

**Model:** grok-4.7 (see model-routing.md).