---
name: project-handoff
description: Prepare a concise continuation package for the next session after implementation, testing, and review. Use when the current work cycle is ending and a fresh developer or agent session must continue without relying on chat history.
---

# project-handoff

## Quick start
Use this skill at the end of every implementation session.

## Inputs
- One approved implementation issue
- The implementation package
- The actual code changes applied by the developer
- Test results
- Review results
- `06-progress-tracker.md`
- Optional: `02-architecture.md` only if architectural context helps explain the next step

## Process
1. Summarize what was worked on in the current session.
2. Record which files changed and what meaningful decisions were made.
3. Note any deviations between the AI-generated implementation and the developer-applied implementation.
4. Record the outcome of tests and review.
5. Capture unresolved issues, blockers, and risks.
6. Recommend the next best issue or action.
7. Specify what should be updated in the progress tracker.
8. Return a concise handoff note for a fresh session.

## Output
Produce a markdown handoff note with:
- session summary
- issue worked on
- files changed
- key implementation decisions
- deviations from original plan
- test outcomes
- review outcomes
- unresolved issues
- blockers
- next recommended step
- progress tracker update notes

## Guardrails
- Capture reality, not intention.
- Be concise but complete.
- Explicitly record changes made by the developer that differ from the AI proposal.
- Include enough context for a fresh session to continue safely.
- Do not rely on chat history as part of the handoff.