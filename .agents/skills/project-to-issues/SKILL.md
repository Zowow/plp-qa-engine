---
name: project-to-issues
description: Break an approved PRD slice into thin vertical implementation issues. Use when the user wants agent-ready issues derived from project planning docs and architecture constraints.
---

# project-to-issues

## Quick start
Use this skill after a PRD slice has been approved and before implementation begins.

## Inputs
- Approved PRD slice
- `02-architecture.md`
- `04-code-standards.md`
- `05-ai-workflow-rules.md`
- `06-progress-tracker.md`

## Process
1. Read the selected PRD slice and identify the smallest end-to-end outcomes.
2. Use `02-architecture.md` as the implementation-facing architecture summary.
3. Break the work into vertical slices, not layer-by-layer tasks.
4. For each issue, define scope, touched layers, acceptance checks, dependencies, and implementation mode.
5. Flag issues that are too large, too coupled, or too ambiguous.
6. Order the issues so earlier slices validate architecture and workflow assumptions early.
7. Return a list of independently understandable implementation issues.

## Output
Produce a markdown list of issues with:
- title
- objective
- why it matters
- scope
- touched layers
- constraints
- acceptance checks
- dependencies
- implementation mode

## Guardrails
- Do not write code.
- Do not create horizontal slices unless strictly necessary.
- Keep each issue small enough for one work cycle.
- Preserve architecture, security, and workflow constraints from source docs.
- Prefer slices that prove real behavior over setup-only tasks.