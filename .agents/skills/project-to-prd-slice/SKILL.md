---
name: project-to-prd-slice
description: Convert a selected feature or milestone into a narrow implementation brief that is specific enough for issue slicing. Use when feature direction is clear and the next step is to create a buildable slice.
---

# project-to-prd-slice

## Quick start
Use this skill after the feature has been clarified and before creating implementation issues.

## Inputs
- `artifacts.md`
- `system-architecture.md`
- `01-product-overview.md`
- `05-ai-workflow-rules.md`
- `06-progress-tracker.md`
- Optional output from `project-domain-model`
- The selected feature, milestone, or user story group
- Optional: `02-architecture.md` for implementation-facing shorthand

## Process
1. Read the selected feature context and identify the smallest meaningful outcome worth implementing next.
2. Define the user or system behavior that this slice must prove.
3. Determine what is in scope and explicitly exclude nearby but non-essential behavior.
4. Pull in the architecture, security, data, and workflow constraints that apply to the slice.
5. Identify dependencies, assumptions, and risks.
6. Write acceptance criteria that can drive implementation and testing.
7. If both architecture files are provided and conflict, treat `system-architecture.md` as authoritative and flag the mismatch.
8. Return a compact implementation brief suitable for issue slicing.

## Output
Produce a markdown implementation brief with:
- slice title
- objective
- why this slice matters
- in-scope behavior
- out-of-scope behavior
- user or system outcome
- architecture constraints
- data/security constraints
- acceptance criteria
- dependencies
- risks
- assumptions
- definition of success

## Guardrails
- Keep the slice narrow enough for one focused implementation cycle.
- Do not turn this into a full PRD for the whole product.
- Preserve the constraints from the source docs.
- Avoid vague acceptance criteria.
- If the slice is still too large, say so and shrink it.