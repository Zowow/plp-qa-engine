---
name: project-to-code-implementation
description: Generate a developer-facing implementation package for one approved issue, including concrete code changes, affected files, and rationale. Use when the developer wants AI-generated implementation guidance but will manually apply or adapt the code.
---

# project-to-code-implementation

## Quick start
Use this skill after one issue has been selected from `project-to-issues` and approved for implementation.

## Inputs
- One approved implementation issue
- `02-architecture.md`
- `03-ui-context.md` if UI is involved
- `04-code-standards.md`
- `05-ai-workflow-rules.md`
- Current codebase context
- Relevant existing files, modules, or interfaces
- Optional: `system-architecture.md` only when the issue affects core boundaries, cross-cutting flows, or architecture-sensitive behavior

## Process
1. Read the issue and identify the exact behavior to implement.
2. Use `02-architecture.md` as the default implementation-facing architecture context.
3. If the issue touches core boundaries or cross-cutting architecture, consult `system-architecture.md` as the authority.
4. Inspect the relevant modules and coding standards.
5. Determine the minimum set of files to create or modify.
6. Propose a coherent implementation strategy aligned with the architecture.
7. Generate exact code blocks for each file that needs to be created or changed.
8. Explain why each file changes and how the implementation satisfies the issue.
9. Provide the recommended order for applying changes manually.
10. Include verification notes, risks, and any assumptions that affect implementation.

## Output
Produce a markdown implementation package with:
- issue summary
- implementation strategy
- affected files list
- files to create
- files to modify
- exact code blocks per file
- explanation of each code change
- recommended application sequence
- migration or config notes if applicable
- known risks
- post-change verification checklist

## Guardrails
- Do not modify unrelated areas of the system.
- Prefer minimal, coherent changes.
- Preserve architecture and module boundaries.
- Surface uncertainty instead of guessing.
- If multiple implementation paths exist, recommend one and briefly justify it.
- If both architecture files are provided and conflict, treat `system-architecture.md` as authoritative and flag the mismatch.
- This skill generates code for developer review and manual application; it does not assume autonomous commit rights.