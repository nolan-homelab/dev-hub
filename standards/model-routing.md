# Dev Hub model routing

Route models by phase to balance reasoning quality and token cost. The Mission Control host
sets the active model; phase tools record recommendations in `02-checklist.json`.

## Phase to model

| Phase | Tool | Recommended model | Role |
| --- | --- | --- | --- |
| 1 | Phase1_StartResearch | grok-4.7 | Requirements, clarify, constitution choice |
| 2 | Phase2_OptimizeAndStage | grok-4.7 | Edge cases, context budget, staging |
| 3 | Phase3_PlanSprints | grok-4.7 | Sprint breakdown and dependencies |
| 4 | Phase4_InitBranch | composer-2.5 | Git branch, scaffold (non-fast) |
| 5 | Phase5_ReviewPlanAndScaffold | grok-4.7 | Plan and diff review |
| 6 | Phase6_ExecuteSprint | composer-2.5 | Implementation (non-fast) |
| 7 | Phase7_EndToEndVerify | grok-4.7 | Test strategy and e2e report |
| 8 | Phase8_PrepareRelease | composer-2.5 | README, PR TL;DR, staging (non-fast) |

## Token discipline

- Each phase loads only artifacts listed in `02-checklist.json` → `loadOnly`.
- Do not inject full `standards/` into the agent; load `STACK.md` plus the active constitution
  and the skill for the current phase.
- Prefer file paths and symbol names over pasting large code blocks in chat.
- Summarize prior phases in three to six bullets before starting the next phase.
- If estimated context exceeds 40k tokens, split the feature in `03-sprints.md` before Phase 6.

## Security

- Never paste secrets, production data, or credentials into prompts. Use Secret Guard in
  `.github/hooks/` and `standards/governance/ai-usage.md`.
- Agents must not push, merge, open PRs, or deploy without explicit human approval.