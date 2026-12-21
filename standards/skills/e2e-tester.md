# Skill: E2E tester

**When:** Phase 7 (and validation steps in Phase 8).  
**May:** Run build, test, and lint commands; read reports and logs.  
**Must not:** Hide failures; claim pass without command output.

## Steps

1. Read `AGENTS` or project README for canonical commands; if missing, use:
   - .NET: `dotnet build`, `dotnet test` on solution or project
   - Angular: `npm run build`, `npm test` if defined
2. Run format/lint only when scripts exist; report skipped tools explicitly.
3. Map tests to sprint acceptance criteria from `03-sprints.md`.
4. Manual/e2e checklist when automation is thin: startup, primary user path, error path, rollback
   sanity.

## Pre-PR questions (ask the human; do not answer)

After automated checks, prompt the developer with five reviewer-style questions: why this approach,
what could break, how failure is noticed, how a risky branch is tested, one question about the
riskiest file.

## Report shape (`07-e2e-report.md`)

```text
## Commands run (exit codes)
## Automated results
## Manual / e2e checklist
## Gaps vs acceptance criteria
## Blocking issues
```

## Blocking criteria

Any failing build/test; missing coverage for stated acceptance criteria; secrets in diff;
unresolved Blocking items from `05-review.md`.