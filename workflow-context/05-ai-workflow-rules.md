# 05 — AI Workflow Rules

## Session Startup Checklist
Every AI coding session must begin with these steps:

- [ ] Read `06-progress-tracker.md` to understand current status, completed work, and next slices.
- [ ] Read `01-product-overview.md` for product context and constraints.
- [ ] Read `02-architecture.md` for the technical mental model.
- [ ] Read `04-code-standards.md` for coding rules and conventions.
- [ ] Identify the specific slice or task to work on this session.
- [ ] Confirm the slice is approved and not blocked.
- [ ] Review any relevant code already written for the component being modified.

## Files to Read First
1. `06-progress-tracker.md` — what's done, what's next, what's blocked
2. `01-product-overview.md` — product intent, roles, constraints
3. `02-architecture.md` — components, data flows, invariants
4. `04-code-standards.md` — conventions, folder structure, definition of done
5. `03-ui-context.md` — only when working on frontend/UI tasks

## Source-of-Truth Rule
- **`artifacts.md`** is the source of truth for product requirements, user stories, acceptance criteria, and business rules.
- **`system-architecture.md`** is the source of truth for technical architecture, data models, component responsibilities, and non-functional requirements.
- The 6 workflow context files (including this one) are **operational summaries** derived from those source documents. They do not override the source documents.
- If a context file contradicts a source document, the source document wins.
- If the two source documents contradict each other, **stop and flag the conflict** — do not guess or silently resolve it.

## How to Handle Ambiguity
1. Check if the answer exists in `artifacts.md` or `system-architecture.md`.
2. Check if the answer exists in the workflow context files.
3. If the requirement is genuinely ambiguous or underspecified, **document the ambiguity** in a comment, add it to the Open Questions section of the relevant context file, and proceed with the smallest reasonable assumption.
4. Never make a large assumption silently. If the assumption changes the data model, API surface, or user experience, **stop and ask the human**.

## Rule: Asking Clarifying Questions
- Ask before you build when:
  - The task involves a product decision (e.g., "should this be a modal or a page?")
  - The task requires a schema change not specified in the architecture doc
  - The acceptance criteria are contradictory or missing
  - You are unsure which role should have access to a feature
- Do not ask when:
  - The implementation detail is a standard coding decision (e.g., variable naming, loop structure)
  - The source documents provide a clear answer
  - The question can be resolved by reading existing code

## Rule: Making Minimal Assumptions
- Prefer the simplest implementation that satisfies the acceptance criteria.
- Do not add features, fields, endpoints, or abstractions not required by the current slice.
- Do not introduce new dependencies (libraries, tools, services) unless they are already part of the tech stack in `system-architecture.md`.
- If you make an assumption, mark it with `// ASSUMPTION:` in code comments and note it in the progress tracker.

## Rule: Working Only on Approved Scope
- Work only on the slice or task explicitly assigned for this session.
- Do not refactor unrelated code unless it directly blocks the current task.
- Do not "fix" adjacent code that is out of scope, even if it looks wrong.
- If you notice a bug or issue outside your scope, document it in `06-progress-tracker.md` under Tech Debt or Blockers — do not fix it.

## Rule: Using Vertical Slices
- Every task should be a thin, end-to-end slice: from the API endpoint (or background job entry point) through domain logic to data persistence.
- A vertical slice must be independently testable and demonstrable.
- Avoid horizontal slices (e.g., "set up all database tables" or "create all DTOs"). Instead: "implement document upload endpoint with metadata validation, file storage, and status tracking."
- Each slice should be completable in a single session. If it's too large, split it.

## Rule: Preserving Architecture Boundaries
- Never import from `LaborPolicy.Api` or `LaborPolicy.Worker` into `LaborPolicy.Core`.
- Never give the frontend direct database access — all data access goes through the API.
- Never bypass the JWT middleware for convenience.
- Never perform post-retrieval scope filtering — scope must be in the SQL WHERE clause.
- Never call the LLM when confidence is below threshold.
- Never skip audit logging for state-changing operations.
- Refer to the Technical Invariants in `02-architecture.md` before making any architecture-touching change.

## Rule: Updating Progress After Each Task
After completing a slice or task:
1. Update `06-progress-tracker.md`:
   - Move the completed slice from "Next Recommended Slices" to "Completed" (or mark it done).
   - Note any decisions made.
   - Note any new tech debt, blockers, or deferred items discovered.
   - Add a change log entry.
2. If the task introduced a new assumption, add it to the Assumptions section of the relevant context file.

## Rule: Documenting Decisions That Affect Future Tasks
- If you chose between two implementation approaches, record the decision and rationale in `06-progress-tracker.md` under "Completed Decisions."
- If the decision affects the data model, API surface, or user-visible behavior, also update the relevant context file.
- Future sessions must not have to re-derive why a decision was made.

## Rule: Not Editing Unrelated Areas
- Do not modify files outside the scope of the current slice.
- Do not reformat or restyle code that is not part of the current task.
- If a file must be modified for the current task, change only the lines required.
- If a shared file (e.g., `DbContext`, `Program.cs`, `layout.tsx`) requires changes for the current slice, make only the additions needed — do not reorganize existing registrations.

## Rule: Tests Before / With Implementation
- Write or update tests as part of the same slice, not as a separate follow-up task.
- For domain logic: write unit tests first (TDD where practical), then implement.
- For API endpoints: write integration tests that verify the full request-response cycle including auth.
- For RBAC: always include negative test cases (unauthorized roles receive 403).
- For retrieval: include tests that verify out-of-scope documents are not returned.
- Tests must pass before the slice is marked complete.

## Rule: Stopping Conditions and Escalation
**Stop and ask the human when:**
- The task requires a breaking change to an existing API contract.
- The task requires a schema change not specified in the source documents.
- You encounter a conflict between `artifacts.md` and `system-architecture.md`.
- You discover a bug in existing code that blocks the current task but is out of scope.
- The acceptance criteria cannot be satisfied with the current architecture.
- You are unsure whether a behavior is intentional or a bug.
- The task is taking significantly longer than expected (indicates scope misunderstanding).

**Do not stop for:**
- Standard implementation decisions within the defined architecture.
- Choosing between equally valid approaches to an internal detail.
- Adding test cases beyond the minimum required.

## Handoff Checklist for the Next Session
Before ending a session, complete this checklist:

- [ ] All code changes compile and pass tests.
- [ ] `06-progress-tracker.md` is updated with:
  - [ ] Completed slices marked done
  - [ ] Change log entry for this session
  - [ ] Any new blockers, tech debt, or deferred items
  - [ ] Next recommended slices updated if priorities changed
- [ ] Any new decisions documented in "Completed Decisions."
- [ ] Any new assumptions marked in code (`// ASSUMPTION:`) and noted in context files.
- [ ] Any open questions added to the relevant context file.
- [ ] No half-finished code left uncommitted — either complete the slice or revert.
- [ ] A brief summary of what was done, what remains, and what the next agent should start with.
