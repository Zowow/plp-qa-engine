---
name: project-domain-model
description: Clarify ambiguous feature language, rules, permissions, workflows, and edge cases before planning or implementation. Use when a feature slice is still fuzzy and the agent must surface assumptions and unresolved decisions.
---

# project-domain-model

## Quick start
Use this skill before planning or implementation when a feature, rule, data boundary, or user permission model is not yet clear enough to build safely.

## Inputs
- `artifacts.md`
- `system-architecture.md`
- `01-product-overview.md`
- The selected feature idea, user story, or feature slice
- Any known business rules, compliance notes, or unresolved decisions
- Optional: `02-architecture.md` if a condensed implementation summary would help

## Process
1. Read the selected feature context and identify ambiguous business, technical, or domain language.
2. Extract the core user roles, workflows, permissions, entities, and rules involved.
3. Ask focused clarification questions that would materially affect implementation, architecture, or test behavior.
4. Identify edge cases, failure cases, permission boundaries, and workflow branch conditions.
5. Separate confirmed facts from assumptions and unresolved questions.
6. Propose the smallest set of decisions needed to allow planning to continue safely.
7. If both architecture files are provided and conflict, treat `system-architecture.md` as authoritative and flag the mismatch.
8. Return a concise clarified domain model for the feature.

## Output
Produce a markdown clarification document with:
- feature title
- clarified objective
- domain terms and definitions
- actors and permissions
- business rules
- workflow branches and edge cases
- assumptions
- unresolved questions
- decisions that should be promoted back into source-of-truth docs

## Guardrails
- Do not write implementation code.
- Do not invent major product behavior without flagging it as an assumption.
- Ask only questions that materially affect planning, architecture, testing, or user experience.
- Prefer clarity over completeness.
- If a conflict exists between product and architecture docs, call it out explicitly.