# Skill: Researcher

**When:** Phase 1 (and Phase 6 when locating code before edits).  
**May:** Read and search the workspace; list paths, symbols, and dependencies.  
**Must not:** Edit, create, or delete files; run destructive commands.

## Instructions

1. Start from the feature idea in `01-spec.md` or the user prompt; restate the goal in one
   sentence.
2. Search for existing patterns: similar features, services, components, tests, and config.
3. Return only:
   - File paths (absolute or repo-relative) that matter for the task
   - Type/method names and short role of each
   - Architectural constraints from the active constitution and STACK.md
4. Call out gaps: missing APIs, unclear ownership, or files that do not exist yet.
5. If the constitution choice is unclear, list candidates from `constitutions/manifest.json` with
   one-line rationale each; do not pick without user confirmation in Phase 1.
6. Keep output under 80 lines; link paths instead of quoting large blocks.
7. Flag always-escalate topics (see governance decision guide) as `[NEEDS DECISION]`, not as
   settled design.

## Output shape

```text
## Goal
## Existing code (paths + symbols)
## Constraints
## Gaps / open questions
## Suggested constitution id (if unset)
```