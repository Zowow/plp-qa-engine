---
name: project-setup-plan
description: Plan and document the initial full-stack project skeleton, dependencies, and startup steps from existing specs and architecture. Use when the project is at the “no code yet” or “early skeleton” stage and you want a repeatable, stack-aware setup guide.
---

# project-setup-plan

## Quick start
Use this skill once near the start of a project (or when re-platforming). It reads your specs and architecture docs and produces a **Project Setup Guide** in markdown that:

- explains the repo structure,
- tells you which tools and SDKs to install,
- lists backend and frontend scaffolding commands,
- lists core packages/dependencies to add,
- outlines env/config and secrets,
- shows how to run the stack locally for the first vertical slice.

This skill assumes your stack is defined in `system-architecture.md` (for example: Next.js, ASP.NET Core, PostgreSQL, Redis, Semantic Kernel, OpenAI, Docker, GitHub Actions). It adapts details based on that file.

## Inputs
- `artifacts.md` – roles, flows, user stories, rules, DoD.
- `system-architecture.md` – authoritative architecture spec (stack, components, data, infra).
- Optional: `01-product-overview.md` – condensed product context.
- Optional: `02-architecture.md` – condensed implementation-facing architecture.
- Optional: `04-code-standards.md` – existing conventions, if available.

## Process
1. **Understand the product and architecture**  
   1.1. Read `artifacts.md` to identify primary flows and critical constraints.  
   1.2. Read `system-architecture.md` to determine:
        - frontend tech (e.g., Next.js + TypeScript),
        - backend tech (e.g., ASP.NET Core),
        - data stores (e.g., PostgreSQL, pgvector),
        - caching/queues (e.g., Redis, background jobs),
        - AI layer (e.g., Semantic Kernel, OpenAI),
        - infra (e.g., Docker, CI/CD).  
   1.3. If `02-architecture.md` exists, use it as shorthand but treat `system-architecture.md` as authoritative.

2. **Identify core runtime components**  
   2.1. List the major components: frontend app, backend API, background worker(s), data stores, caches, AI orchestration layer, observability.  
   2.2. For each, note responsibilities and primary tech stack.

3. **Plan repository structure**  
   3.1. Decide monorepo vs multi-repo based on `system-architecture.md`.  
   3.2. Propose a top-level folder layout, e.g.:  
       - `apps/web` (Next.js)  
       - `apps/api` (ASP.NET Core)  
       - `apps/jobs` (background processing, if separate)  
       - `libs/` (shared libraries/domain)  
       - `infra/` (Docker, scripts, IaC)  
       - `docs/` (architecture, RAG docs)  
       - `tests/` (end-to-end/integration tests).  
   3.3. Map each folder to a runtime component.

4. **Define initial projects/modules**  
   4.1. For the backend: outline one main API project plus any initial class library projects (e.g., domain, application, infrastructure).  
   4.2. For the frontend: outline the base Next.js app (routes/pages, app router, shared UI).  
   4.3. Identify an initial background job or job host if the architecture includes background processing.  
   4.4. Identify at least one shared library/module for common contracts, DTOs, and utilities.

5. **Plan prerequisites and tools**  
   5.1. Determine required tools and versions from `system-architecture.md` (e.g., Node LTS, .NET SDK version, PostgreSQL version, Docker, Git).  
   5.2. List the tools to install with example commands (e.g., `dotnet --version`, `node -v`) to verify installation.  
   5.3. Include any recommended editor tooling (e.g., VS Code extensions, linters, formatters) that align with `04-code-standards.md`.

6. **Plan backend scaffolding**  
   6.1. Based on the backend stack (e.g., ASP.NET Core), propose:
        - commands to create the solution and API project,
        - key packages (e.g., auth, ORM, pgvector integration, caching, Semantic Kernel bindings),
        - initial folder structure inside the API project (controllers, services, domain models, infrastructure).  
   6.2. Explain what each command does and where it should be run.  
   6.3. Align naming with the architecture (service names, namespaces, project names).

7. **Plan frontend scaffolding**  
   7.1. Based on the frontend stack (e.g., Next.js + Tailwind), propose:
        - commands to create the base app,
        - key dependencies (e.g., UI framework, state management, HTTP client),
        - initial folder structure (app/pages, components, features, hooks).  
   7.2. Explain which initial pages/routes to create for the first vertical slice (e.g., login, query page, admin dashboard skeleton).  
   7.3. Align routing and UI behavior with flows in `artifacts.md`.

8. **Plan data and AI configuration**  
   8.1. Using `system-architecture.md`, outline:
        - core database schema pieces needed for the first slice (e.g., users, documents, chunks, jobs, logs),  
        - connection strategy for PostgreSQL/pgvector,  
        - initial Redis usage (caching, sessions, jobs),  
        - how Semantic Kernel/OpenAI configs will be wired (e.g., config classes, DI registrations).  
   8.2. List required env vars and configuration keys by name (e.g., `DATABASE_URL`, `REDIS_URL`, `OPENAI_API_KEY`, `EMBEDDINGS_MODEL`).  
   8.3. Suggest where to store env (e.g., `.env.local`, user secrets, CI secrets).

9. **Plan infra and CI/CD basics**  
   9.1. Suggest initial Dockerfiles or docker-compose layout based on architecture (API, web, DB, Redis, background jobs).  
   9.2. Outline a minimal CI pipeline (build + test + lint) and a minimal CD pipeline (build images, push, deploy).  
   9.3. Highlight which parts must be implemented for local dev vs which can be deferred.

10. **Plan observability and test scaffolding**  
    10.1. Describe baseline logging strategy (central logger, structured logs, correlation IDs).  
    10.2. Suggest where to place integration/E2E tests for the first slice.  
    10.3. Ensure the plan leaves clear hooks for `project-tdd` and `project-review` (test project layout, naming conventions, etc.).

11. **Prioritize setup tasks**  
    11.1. Identify the minimum skeleton needed to support the **first vertical slice** (one end-to-end behavior).  
    11.2. Group tasks into:
         - **Now** – required before first slice,
         - **Soon** – early project tasks,
         - **Later** – scale, hardening, advanced infra.  
    11.3. Tie each task back to architecture and product constraints so you understand why it exists.

## Output
Produce a markdown **Project Setup Guide** with sections like:

- Project summary (from `artifacts.md` and `system-architecture.md`)
- Repository layout (folders, modules, and what they’re for)
- Tools and prerequisites (SDKs, CLIs, databases, Docker, etc.)
- Backend setup
  - commands to scaffold the backend project(s),
  - core backend dependencies/packages to install,
  - initial folder/namespace layout,
  - notes linking back to architecture.
- Frontend setup
  - commands to scaffold the frontend app,
  - core frontend dependencies/packages to install,
  - initial routes and components,
  - notes linking back to user flows.
- Data and AI configuration
  - initial schema pieces,
  - connection/config layout,
  - required env vars (names only) for DB, cache, AI providers.
- Infrastructure and CI/CD
  - initial Docker/Docker Compose plan,
  - minimal CI steps (build, test, lint),
  - notes on future deployment.
- Observability and test scaffolding
  - logging strategy,
  - initial test projects/folders.
- First-slice prerequisites
  - explicit checklist: what must be in place before you can run the first vertical slice end-to-end.
- Prioritized setup tasks
  - bullet lists under **Now**, **Soon**, **Later**.

Within the backend and frontend setup sections, **include stack-specific commands and packages** inferred from `system-architecture.md` (for example, if it states ASP.NET Core + Next.js, show typical `dotnet new` and `npx create-next-app` commands, plus relevant packages for auth, ORM, RAG, etc.).

## Guardrails
- Use the stack defined in `system-architecture.md` to choose tools, commands, and packages; do not invent a different stack.  
- If `02-architecture.md` conflicts with `system-architecture.md`, flag the mismatch and follow the latter.  
- Keep commands and packages as *recommendations* for the developer to run consciously, not as assumptions that they already exist.  
- Focus on the minimal skeleton that enables vertical slices and TDD; don’t front-load all possible infrastructure.  
- Keep the guide readable and executable by a single developer following it step by step.