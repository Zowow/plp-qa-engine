---
name: project-review
description: Review one implemented issue against both the selected issue/spec and the repo standards. Use when code and tests are in place and the developer wants a structured quality gate before marking the work complete.
---

# project-review

## Quick start
Use this skill after implementation and test execution for one approved issue.

## Inputs
- One approved implementation issue
- The implementation package
- Test results from `project-tdd`
- Changed files
- `artifacts.md`
- `system-architecture.md`
- `04-code-standards.md`
- Optional: `02-architecture.md` for implementation-facing context comparison

## Process
1. Review the implemented changes against the approved issue and its acceptance checks.
2. Review the same changes against the repo standards and authoritative architecture constraints in `system-architecture.md`.
3. Optionally compare the work against `02-architecture.md` to detect drift in the condensed context file.
4. Identify any drift from the source-of-truth docs.
5. Distinguish critical defects from optional improvements.
6. Evaluate code cohesion, complexity, safety, and test quality.
7. Assess whether the issue is ready to mark complete.
8. Return a structured review report with actionable findings.

## Output
Produce a markdown review report with:
- issue reviewed
- spec alignment findings
- architecture alignment findings
- standards compliance findings
- test quality assessment
- security or performance concerns
- required fixes before merge
- optional improvements
- release readiness recommendation
- context drift notes if any

## Guardrails
- Review on two axes: spec fidelity and standards fidelity.
- Use `system-architecture.md` as the architecture authority.
- Keep findings concrete and actionable.
- Do not request unrelated refactors unless they block maintainability or correctness.
- Separate must-fix issues from nice-to-have improvements.
- Call out any architectural drift explicitly.