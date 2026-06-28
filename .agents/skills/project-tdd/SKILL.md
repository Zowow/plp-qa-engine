---
name: project-tdd
description: Generate and run tests for one approved issue after developer-applied implementation changes. Use when the developer wants AI to own the testing discipline, failure analysis, and validation loop around manually applied code.
---

# project-tdd

## Quick start
Use this skill immediately after the developer applies or adapts the implementation for one approved issue.

## Inputs
- One approved implementation issue
- The implementation package from `project-to-code-implementation`
- The updated codebase after developer-applied changes
- `04-code-standards.md`
- Relevant existing test patterns or test files
- Optional: `02-architecture.md` only if architectural context is needed to design meaningful tests

## Process
1. Read the issue, acceptance checks, and implemented behavior.
2. Determine the smallest set of tests needed to prove the issue works as intended.
3. Create or update test files using existing project testing conventions.
4. Explain what each test proves, including happy path, edge cases, and failure cases.
5. Run the tests or provide the expected execution flow when tool constraints apply.
6. Report pass/fail status clearly.
7. If tests fail, identify the likely cause and suggest the smallest targeted fix.
8. Confirm whether the issue is validated or requires further work.

## Output
Produce a markdown test report with:
- test strategy
- test files to create or update
- exact test code
- explanation of what each test proves
- pass/fail summary
- failing test analysis if any
- suggested fix if needed
- final validation status

## Guardrails
- Focus on behavior, not implementation trivia.
- Cover acceptance criteria, edge cases, and negative paths.
- For permission-sensitive work, include negative authorization tests.
- For decision logic or retrieval workflows, include abstention/no-result tests where relevant.
- Do not hide failing tests.
- Keep fixes targeted to the selected issue.