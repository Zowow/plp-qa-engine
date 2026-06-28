# Project Setup Guide — Philippine Labor Policy Q&A Engine

## Project Summary

The **PLP Q&A Engine** is an internal AI assistant for Philippine SMEs and BPOs. Employees, Department Heads, and HR Admins ask natural-language questions about labor law and company policy. The system answers exclusively from curated, ingested documents (DOLE Labor Code, RA 11210, RA 8187, RA 8972, company handbooks) using a RAG pipeline with hybrid retrieval, confidence-based abstention, and mandatory citations.

**Key behaviors:** async document ingestion, hybrid retrieval (dense + BM25), confidence thresholding with abstention, SSE-streamed answers, nightly RAG evaluation, and real-time admin dashboard via SignalR.

---

## Repository Layout

The project uses a **monorepo** with the following top-level structure:

```
plp-qa-engine/
├── src/
│   ├── web/                              # Next.js frontend application
│   │   ├── src/
│   │   │   ├── app/                      # App Router pages
│   │   │   │   ├── query/                # Query interface
│   │   │   │   ├── admin/                # Admin dashboard
│   │   │   │   │   ├── documents/        # Document management
│   │   │   │   │   ├── flagged/          # Flagged query review
│   │   │   │   │   ├── metrics/          # RAG quality metrics
│   │   │   │   │   └── config/           # System config (Super Admin)
│   │   │   │   └── layout.tsx            # Root layout with auth guard
│   │   │   ├── components/               # Reusable UI components
│   │   │   ├── hooks/                    # Custom hooks (SSE, SignalR, auth)
│   │   │   ├── lib/                      # API client, utilities
│   │   │   ├── types/                    # TypeScript type definitions
│   │   │   └── styles/                   # Tailwind config, global styles
│   │   ├── package.json
│   │   ├── tsconfig.json
│   │   ├── tailwind.config.ts
│   │   └── next.config.ts
│   │
│   └── backend/                          # .NET solution root
│       ├── LaborPolicy.sln
│       ├── LaborPolicy.Api/              # REST API project (ASP.NET Core)
│       │   ├── Controllers/              # Thin HTTP coordinators
│       │   ├── Middleware/               # JWT, error handling, rate limiting
│       │   ├── Models/                   # Request/response DTOs
│       │   ├── Hubs/                     # SignalR hub
│       │   └── Program.cs               # DI registration, pipeline config
│       ├── LaborPolicy.Worker/           # Hangfire background worker
│       │   ├── Jobs/                     # IngestionJob, MaintenanceJob
│       │   └── Program.cs
│       ├── LaborPolicy.Core/            # Shared domain (no infra deps)
│       │   ├── Domain/                   # Entities, value objects, enums
│       │   ├── Interfaces/
│       │   │   ├── Repositories/         # IDocumentRepository, IChunkRepository, etc.
│       │   │   └── Services/             # IDocumentIngestionService, IQueryService, etc.
│       │   └── Constants/                # System-wide constants
│       ├── LaborPolicy.Infrastructure/   # Data access, external services
│       │   ├── Data/                     # EF Core DbContext, migrations
│       │   │   └── Repositories/         # Repository implementations
│       │   ├── Services/                 # Service implementations
│       │   ├── Cache/                    # Redis cache service
│       │   ├── AI/                       # Semantic Kernel, retrieval, re-ranking
│       │   ├── Notifications/            # SignalR notification service
│       │   ├── Audit/                    # Audit logging service
│       │   └── FileStore/                # File storage abstraction
│       └── LaborPolicy.Tests/           # Unit + integration tests
│           ├── Unit/
│           └── Integration/
│
├── infra/                                # Infrastructure files
│   ├── docker/
│   │   ├── Dockerfile.api
│   │   ├── Dockerfile.worker
│   │   ├── Dockerfile.web
│   │   └── Dockerfile.db
│   ├── docker-compose.yml                # Local development stack
│   ├── docker-compose.override.yml       # Dev-specific overrides
│   └── scripts/
│       └── init-db.sql                   # pgvector extension, initial schema
│
├── .github/
│   └── workflows/
│       ├── ci.yml                        # PR checks (build, test, lint)
│       ├── build-and-push.yml            # Main branch → build + push images
│       └── deploy.yml                    # Release → deploy with migration
│
├── docs/                                 # Project documentation
│   ├── system-architecture.md
│   └── artifacts.md
│
├── workflow-context/                     # AI workflow context (existing)
│
├── .agents/                              # Agent skills (existing)
│
├── .env.example                          # Template for environment variables
├── .gitignore
└── README.md
```

### Folder-to-Component Mapping

| Folder | Runtime Component | Technology |
|---|---|---|
| `src/web/` | Next.js Web App (`laborpolicy-ui`) | TypeScript, React, Next.js, Tailwind CSS |
| `src/backend/LaborPolicy.Api/` | ASP.NET Core API (`laborpolicy-api`) | ASP.NET Core .NET 8, C# |
| `src/backend/LaborPolicy.Worker/` | Background Worker (`laborpolicy-worker`) | Hangfire, ASP.NET Core, C# |
| `src/backend/LaborPolicy.Core/` | Shared domain library | C# (no infra dependencies) |
| `src/backend/LaborPolicy.Infrastructure/` | Data access + external services | EF Core, pgvector, Redis, Semantic Kernel |
| `src/backend/LaborPolicy.Tests/` | Test suite | xUnit |
| `infra/` | Docker + CI/CD | Docker, Docker Compose, GitHub Actions |

---

## Tools and Prerequisites

### Required Software

| Tool | Version | Verify Command | Purpose |
|---|---|---|---|
| **.NET SDK** | 8.0 (latest patch) | `dotnet --version` | Backend API, Worker, Core, Infrastructure |
| **Node.js** | 20 LTS or 22 LTS | `node -v` | Next.js frontend |
| **npm** | Bundled with Node | `npm -v` | Package management |
| **PostgreSQL** | 16.x (via Docker) | `docker exec laborpolicy-db psql --version` | Relational data + pgvector |
| **Docker Desktop** | Latest stable | `docker --version` | Container runtime for all services |
| **Docker Compose** | v2 (bundled with Docker Desktop) | `docker compose version` | Local dev stack orchestration |
| **Git** | Latest | `git --version` | Version control |

### Recommended Editor Tooling

| Tool | Purpose |
|---|---|
| **VS Code** or **JetBrains Rider** | Primary IDE |
| **C# Dev Kit** (VS Code extension) | C# IntelliSense, debugging |
| **ESLint** extension | TypeScript/JS linting |
| **Tailwind CSS IntelliSense** extension | Tailwind class autocomplete |
| **Docker** extension | Container management from IDE |
| **Prettier** | Code formatting (frontend) |
| **EditorConfig** | Consistent formatting across editors |

---

## Backend Setup

### 1. Create the .NET Solution and Projects

Run all commands from `src/backend/`:

```powershell
# Create the solution
dotnet new sln -n LaborPolicy

# Create the API project (ASP.NET Core Web API)
dotnet new webapi -n LaborPolicy.Api --framework net8.0 --no-openapi

# Create the Worker project (ASP.NET Core Worker)
dotnet new worker -n LaborPolicy.Worker --framework net8.0

# Create the Core class library (no infrastructure deps)
dotnet new classlib -n LaborPolicy.Core --framework net8.0

# Create the Infrastructure class library
dotnet new classlib -n LaborPolicy.Infrastructure --framework net8.0

# Create the Test project (xUnit)
dotnet new xunit -n LaborPolicy.Tests --framework net8.0

# Add all projects to the solution
dotnet sln add LaborPolicy.Api/LaborPolicy.Api.csproj
dotnet sln add LaborPolicy.Worker/LaborPolicy.Worker.csproj
dotnet sln add LaborPolicy.Core/LaborPolicy.Core.csproj
dotnet sln add LaborPolicy.Infrastructure/LaborPolicy.Infrastructure.csproj
dotnet sln add LaborPolicy.Tests/LaborPolicy.Tests.csproj
```

### 2. Set Up Project References

```powershell
# Infrastructure depends on Core
dotnet add LaborPolicy.Infrastructure/LaborPolicy.Infrastructure.csproj reference LaborPolicy.Core/LaborPolicy.Core.csproj

# API depends on Core and Infrastructure
dotnet add LaborPolicy.Api/LaborPolicy.Api.csproj reference LaborPolicy.Core/LaborPolicy.Core.csproj
dotnet add LaborPolicy.Api/LaborPolicy.Api.csproj reference LaborPolicy.Infrastructure/LaborPolicy.Infrastructure.csproj

# Worker depends on Core and Infrastructure
dotnet add LaborPolicy.Worker/LaborPolicy.Worker.csproj reference LaborPolicy.Core/LaborPolicy.Core.csproj
dotnet add LaborPolicy.Worker/LaborPolicy.Worker.csproj reference LaborPolicy.Infrastructure/LaborPolicy.Infrastructure.csproj

# Tests depends on all projects
dotnet add LaborPolicy.Tests/LaborPolicy.Tests.csproj reference LaborPolicy.Core/LaborPolicy.Core.csproj
dotnet add LaborPolicy.Tests/LaborPolicy.Tests.csproj reference LaborPolicy.Infrastructure/LaborPolicy.Infrastructure.csproj
dotnet add LaborPolicy.Tests/LaborPolicy.Tests.csproj reference LaborPolicy.Api/LaborPolicy.Api.csproj
```

### 3. Install Core Backend NuGet Packages

```powershell
# --- LaborPolicy.Infrastructure ---
# EF Core + PostgreSQL + pgvector
dotnet add LaborPolicy.Infrastructure/ package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add LaborPolicy.Infrastructure/ package Pgvector.EntityFrameworkCore
dotnet add LaborPolicy.Infrastructure/ package Microsoft.EntityFrameworkCore.Design

# Redis
dotnet add LaborPolicy.Infrastructure/ package StackExchange.Redis

# Semantic Kernel (RAG orchestration)
dotnet add LaborPolicy.Infrastructure/ package Microsoft.SemanticKernel
dotnet add LaborPolicy.Infrastructure/ package Microsoft.SemanticKernel.Connectors.OpenAI

# Resilience / retry policies
dotnet add LaborPolicy.Infrastructure/ package Microsoft.Extensions.Http.Polly

# PDF parsing
dotnet add LaborPolicy.Infrastructure/ package UglyToad.PdfPig

# DOCX parsing
dotnet add LaborPolicy.Infrastructure/ package DocumentFormat.OpenXml

# Tiktoken (token counting for chunking)
dotnet add LaborPolicy.Infrastructure/ package Microsoft.ML.Tokenizers

# --- LaborPolicy.Api ---
# JWT authentication
dotnet add LaborPolicy.Api/ package Microsoft.AspNetCore.Authentication.JwtBearer

# SignalR (included in ASP.NET Core but ensure present)
# (SignalR is part of the Microsoft.AspNetCore.App shared framework — no separate package needed)

# Rate limiting (built into .NET 8 via Microsoft.AspNetCore.RateLimiting)
# (No separate package needed for .NET 8)

# Hangfire client (to enqueue jobs from the API)
dotnet add LaborPolicy.Api/ package Hangfire.AspNetCore
dotnet add LaborPolicy.Api/ package Hangfire.PostgreSql

# --- LaborPolicy.Worker ---
# Hangfire server (to process jobs)
dotnet add LaborPolicy.Worker/ package Hangfire.AspNetCore
dotnet add LaborPolicy.Worker/ package Hangfire.PostgreSql

# --- LaborPolicy.Tests ---
dotnet add LaborPolicy.Tests/ package Moq
dotnet add LaborPolicy.Tests/ package FluentAssertions
dotnet add LaborPolicy.Tests/ package Microsoft.AspNetCore.Mvc.Testing
dotnet add LaborPolicy.Tests/ package Microsoft.EntityFrameworkCore.InMemory
```

### 4. Create Backend Folder Structure

After scaffolding, create the directory structure per `04-code-standards.md`:

```powershell
# LaborPolicy.Api
mkdir LaborPolicy.Api/Controllers
mkdir LaborPolicy.Api/Middleware
mkdir LaborPolicy.Api/Models
mkdir LaborPolicy.Api/Hubs

# LaborPolicy.Worker
mkdir LaborPolicy.Worker/Jobs

# LaborPolicy.Core
mkdir LaborPolicy.Core/Domain
mkdir LaborPolicy.Core/Interfaces
mkdir LaborPolicy.Core/Interfaces/Repositories
mkdir LaborPolicy.Core/Interfaces/Services
mkdir LaborPolicy.Core/Constants

# LaborPolicy.Infrastructure
mkdir LaborPolicy.Infrastructure/Data
mkdir LaborPolicy.Infrastructure/Data/Repositories
mkdir LaborPolicy.Infrastructure/Services
mkdir LaborPolicy.Infrastructure/Cache
mkdir LaborPolicy.Infrastructure/AI
mkdir LaborPolicy.Infrastructure/Notifications
mkdir LaborPolicy.Infrastructure/Audit
mkdir LaborPolicy.Infrastructure/FileStore

# LaborPolicy.Tests
mkdir LaborPolicy.Tests/Unit
mkdir LaborPolicy.Tests/Integration
```

### Dependency Flow

```
LaborPolicy.Core  (no external deps)
       ↓
LaborPolicy.Infrastructure  (EF Core, Redis, Semantic Kernel, OpenAI, file I/O)
       ↓
LaborPolicy.Api  /  LaborPolicy.Worker  (entry points — controllers/jobs delegate to services)
```

> [!IMPORTANT]
> **No circular dependencies.** Core → Infrastructure → Api/Worker (one direction only). Controllers and Jobs call Services, never Repositories directly. Repositories never call other Repositories.

---

## Frontend Setup

### 1. Scaffold the Next.js App

Run from `src/web/`:

```powershell
npx -y create-next-app@latest ./ --typescript --tailwind --eslint --app --src-dir --import-alias "@/*" --use-npm
```

This creates a Next.js app with:
- TypeScript enabled
- Tailwind CSS configured
- ESLint configured
- App Router (`src/app/`)
- `@/*` import alias

### 2. Install Core Frontend Dependencies

```powershell
# SignalR client
npm install @microsoft/signalr

# Type-safe API calls (optional, recommended)
npm install axios

# Dev dependencies
npm install -D @types/node prettier
```

### 3. Create Frontend Folder Structure

After scaffolding, create the route and component structure:

```powershell
# App routes
mkdir src/app/query
mkdir src/app/admin
mkdir src/app/admin/documents
mkdir src/app/admin/flagged
mkdir src/app/admin/metrics
mkdir src/app/admin/config

# Feature directories
mkdir src/components
mkdir src/hooks
mkdir src/lib
mkdir src/types
```

### 4. Initial Pages and Routes

| Route | Purpose | First Slice? |
|---|---|---|
| `/query` | Main query interface — question input, streaming answer, citations, feedback | ✅ Yes |
| `/admin/documents` | Document upload, list with ingestion status, retire action | ✅ Yes |
| `/admin/flagged` | Flagged query review queue | Soon |
| `/admin/metrics` | RAG quality metrics dashboard | Soon |
| `/admin/config` | System config (threshold, model, escalation) — Super Admin only | Later |

---

## Data and AI Configuration

### Initial Database Schema (Core Tables for First Slice)

These tables are needed for the first vertical slice (query + ingestion):

| Table | Purpose | First Slice? |
|---|---|---|
| `documents` | Document metadata, status, scope, upload info | ✅ |
| `document_chunks` (pgvector) | Chunk text, `vector(1536)` embeddings, positional metadata | ✅ |
| `query_audit` | Query events: question, outcome, chunks used, answer, latency | ✅ |
| `audit_events` | Immutable event log for all system actions | ✅ |
| `system_config` | Runtime config: confidence threshold, active model | ✅ |
| `feedback` | User ratings + comments | Soon |
| `rag_evaluation_metrics` | Nightly RAG scores, escalation flags | Soon |
| `alerts` | Quality degradation alerts | Later |

### PostgreSQL + pgvector Connection

- **Provider:** `Npgsql.EntityFrameworkCore.PostgreSQL` + `Pgvector.EntityFrameworkCore`
- **Connection strategy:** EF Core `DbContext` registered as scoped in DI. Connection string from environment variable.
- **Migrations:** EF Core Code First migrations stored in `LaborPolicy.Infrastructure/Data/Migrations/`.
- **pgvector setup:** The `vector` extension is enabled via an initial migration or `init-db.sql` script.

### Redis Connection

- **Client:** `StackExchange.Redis` with connection multiplexing.
- **Usage:** Semantic response cache only (key pattern: `query:v1:{sha256(normalized_question + scope_hash)}`).
- **Failure mode:** Cache miss on Redis error — non-fatal.

### Semantic Kernel / OpenAI Wiring

- **Semantic Kernel** is registered in DI in both `LaborPolicy.Api` and `LaborPolicy.Worker` `Program.cs`.
- **OpenAI config:** API key, model names, and embedding model are loaded from environment variables.
- **DI registrations:**
  - `Kernel` (Semantic Kernel)
  - `IChatCompletionService` (gpt-4o-mini / gpt-4o)
  - `ITextEmbeddingGenerationService` (text-embedding-3-small)

### Required Environment Variables

```env
# --- Database ---
DATABASE_CONNECTION_STRING=Host=localhost;Port=5432;Database=laborpolicy;Username=laborpolicy;Password=devpassword

# --- Redis ---
REDIS_CONNECTION_STRING=localhost:6379

# --- OpenAI ---
OPENAI_API_KEY=sk-...
OPENAI_EMBEDDING_MODEL=text-embedding-3-small
OPENAI_GENERATION_MODEL=gpt-4o-mini
OPENAI_ESCALATION_MODEL=gpt-4o

# --- JWT / Auth ---
JWT_AUTHORITY=https://your-idp.example.com
JWT_AUDIENCE=laborpolicy-api

# --- ASP.NET Core ---
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=http://+:5000

# --- Hangfire ---
HANGFIRE_POLLING_INTERVAL_SECONDS=15

# --- Application ---
CONFIDENCE_THRESHOLD=0.75
FILE_STORE_PATH=/app/uploads

# --- Next.js ---
NEXT_PUBLIC_API_URL=http://localhost:5000
```

### Where to Store Environment Variables

| Context | Method |
|---|---|
| **Local development** | `.env` file at project root (gitignored) + Docker Compose `env_file` |
| **Backend dev (without Docker)** | .NET User Secrets (`dotnet user-secrets`) |
| **CI/CD** | GitHub Actions Secrets |
| **Production** | Docker runtime environment injection / secrets store |

> [!WARNING]
> Create a `.env.example` file with all keys (no values) committed to the repo. The actual `.env` file must be in `.gitignore`.

---

## Infrastructure and CI/CD

### Docker Compose (Local Development)

```yaml
# infra/docker-compose.yml
services:
  db:
    image: pgvector/pgvector:pg16
    container_name: laborpolicy-db
    environment:
      POSTGRES_DB: laborpolicy
      POSTGRES_USER: laborpolicy
      POSTGRES_PASSWORD: devpassword
    ports:
      - "5432:5432"
    volumes:
      - pgdata:/var/lib/postgresql/data
      - ./scripts/init-db.sql:/docker-entrypoint-initdb.d/init-db.sql
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U laborpolicy"]
      interval: 5s
      timeout: 5s
      retries: 5

  redis:
    image: redis:7-alpine
    container_name: laborpolicy-redis
    ports:
      - "6379:6379"
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 5s
      timeout: 5s
      retries: 5

  api:
    build:
      context: ../src/backend
      dockerfile: ../../infra/docker/Dockerfile.api
    container_name: laborpolicy-api
    ports:
      - "5000:5000"
    env_file:
      - ../.env
    depends_on:
      db:
        condition: service_healthy
      redis:
        condition: service_healthy

  worker:
    build:
      context: ../src/backend
      dockerfile: ../../infra/docker/Dockerfile.worker
    container_name: laborpolicy-worker
    env_file:
      - ../.env
    depends_on:
      db:
        condition: service_healthy
      redis:
        condition: service_healthy

  web:
    build:
      context: ../src/web
      dockerfile: ../../infra/docker/Dockerfile.web
    container_name: laborpolicy-ui
    ports:
      - "3000:3000"
    environment:
      - NEXT_PUBLIC_API_URL=http://api:5000
    depends_on:
      - api

volumes:
  pgdata:
```

### pgvector Init Script

```sql
-- infra/scripts/init-db.sql
CREATE EXTENSION IF NOT EXISTS vector;
```

### Dockerfiles (Initial Skeletons)

These will be fleshed out during implementation. Initial plan:

| Dockerfile | Base Image | Build Step | Notes |
|---|---|---|---|
| `Dockerfile.api` | `mcr.microsoft.com/dotnet/aspnet:8.0` | Multi-stage: SDK build → runtime | Restores, builds, publishes `LaborPolicy.Api` |
| `Dockerfile.worker` | `mcr.microsoft.com/dotnet/aspnet:8.0` | Multi-stage: SDK build → runtime | Same solution, publishes `LaborPolicy.Worker` |
| `Dockerfile.web` | `node:20-alpine` | Multi-stage: build → standalone Next.js | `npm ci` → `npm run build` → standalone output |
| `Dockerfile.db` | `pgvector/pgvector:pg16` | Copies init scripts | Pre-installs pgvector extension |

### CI Pipeline (Minimal — `ci.yml`)

```yaml
# .github/workflows/ci.yml
name: CI
on: [pull_request]
jobs:
  backend:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: '8.0.x' }
      - run: dotnet restore src/backend/LaborPolicy.sln
      - run: dotnet build src/backend/LaborPolicy.sln --no-restore
      - run: dotnet test src/backend/LaborPolicy.sln --no-build

  frontend:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-node@v4
        with: { node-version: '20' }
      - run: npm ci
        working-directory: src/web
      - run: npm run lint
        working-directory: src/web
      - run: npm run build
        working-directory: src/web
```

> [!NOTE]
> `build-and-push.yml` and `deploy.yml` are deferred to Phase 4 (Production Deployment). The CI pipeline above is sufficient for development.

---

## Observability and Test Scaffolding

### Logging Strategy

- **Backend:** Structured JSON logs to stdout using the built-in ASP.NET Core `ILogger` with JSON formatting.
- **Required fields per log line:** `timestamp`, `level`, `component`, `traceId`, `userId`, `documentId`, `durationMs`, `outcome`, `errorDetails`.
- **Sensitive data rules:** Never log raw JWT tokens, full question text (use hash), or API keys.
- **Per-request traceId:** Generate a correlation ID at API entry; propagate through all log lines.

### Test Project Layout

```
LaborPolicy.Tests/
├── Unit/
│   ├── Core/                      # Domain entity, value object tests
│   ├── Services/                  # Service logic tests (mocked deps)
│   └── AI/                        # Semantic Kernel component tests
└── Integration/
    ├── Api/                       # API endpoint tests (WebApplicationFactory)
    ├── Repositories/              # Repository tests (test DB)
    └── Ingestion/                 # Ingestion pipeline tests
```

- **Framework:** xUnit + FluentAssertions + Moq
- **API integration tests:** `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`)
- **Database tests:** In-memory EF Core provider for unit tests; consider Testcontainers for integration tests (deferred decision per `04-code-standards.md` open questions)

---

## First-Slice Prerequisites

The **first vertical slice** is: **Submit a query → retrieve context → get a cited answer (or abstention)**.

This requires the following to be in place:

- [ ] .NET solution with all 5 projects created and references wired
- [ ] Next.js app scaffolded with query page route
- [ ] PostgreSQL + pgvector running (Docker Compose)
- [ ] Redis running (Docker Compose)
- [ ] EF Core DbContext with `documents` and `document_chunks` tables migrated
- [ ] `system_config` table with `confidence_threshold` seed value
- [ ] At least one document ingested (can be manual/seeded for dev)
- [ ] Semantic Kernel registered in API DI with OpenAI connectors
- [ ] `POST /api/query` endpoint wired through: normalization → cache check → retrieval → re-ranking → confidence → prompt → SSE stream → citation
- [ ] `.env` file with valid `OPENAI_API_KEY`
- [ ] Basic JWT validation middleware (can use a dev-mode bypass initially)

---

## Prioritized Setup Tasks

### Now — Required Before First Slice

| # | Task | Rationale |
|---|---|---|
| 1 | Install prerequisites (Node 20 LTS, .NET 8 SDK, Docker Desktop) | Can't proceed without tools |
| 2 | Create .NET solution + 5 projects + references | Backend skeleton |
| 3 | Scaffold Next.js app with TypeScript + Tailwind + App Router | Frontend skeleton |
| 4 | Create `docker-compose.yml` with PostgreSQL (pgvector) + Redis | Data infrastructure |
| 5 | Create `.env.example` and `.env` with all required keys | Configuration |
| 6 | Set up EF Core DbContext with `documents`, `document_chunks`, `system_config`, `audit_events`, `query_audit` tables | Core schema |
| 7 | Run initial EF Core migration and verify pgvector extension | Database ready |
| 8 | Register Semantic Kernel + OpenAI services in API DI | RAG pipeline wiring |
| 9 | Implement `POST /api/query` endpoint (thin controller → query service) | First API endpoint |
| 10 | Implement retrieval service (hybrid: dense + BM25) | Core RAG |
| 11 | Implement re-ranking (RRF), confidence evaluator, prompt builder | Full query pipeline |
| 12 | Implement SSE streaming response | Answer delivery |
| 13 | Implement citation formatter | Required output |
| 14 | Seed a test document with chunks for dev | Testable end-to-end |
| 15 | Create query page in Next.js (input → SSE stream → citations) | Frontend for first slice |

### Soon — Early Project Tasks

| # | Task | Rationale |
|---|---|---|
| 16 | JWT authentication middleware (ASP.NET Core) | Security layer |
| 17 | RBAC authorization policies per role | Access control |
| 18 | `POST /api/documents/upload` endpoint + file storage | Document ingestion API |
| 19 | Hangfire setup in Worker project + ingestion job | Async ingestion |
| 20 | Document parsing (PdfPig for PDF, OpenXML for DOCX) | Ingestion pipeline |
| 21 | Semantic chunking service (400-600 tokens, paragraph-aware) | Chunking |
| 22 | Redis semantic cache (query → cache lookup → cache write) | Performance |
| 23 | SignalR hub + notification service | Real-time admin updates |
| 24 | Admin dashboard: document list with status | Admin UX |
| 25 | Feedback endpoint + UI | User feedback loop |
| 26 | Audit logging service | Compliance |
| 27 | Unit + integration test suite setup | Quality gate |
| 28 | `feedback` table migration | Feedback storage |
| 29 | `rag_evaluation_metrics` + `alerts` table migrations | Evaluation storage |

### Later — Scale, Hardening, Advanced Infra

| # | Task | Rationale |
|---|---|---|
| 30 | Nightly maintenance job (expiry, cleanup, evaluation) | Operational automation |
| 31 | Model escalation logic (3-night faithfulness check) | Quality auto-remediation |
| 32 | Rate limiting middleware | Abuse prevention |
| 33 | Dockerfiles for all services (multi-stage builds) | Container packaging |
| 34 | `ci.yml` GitHub Actions workflow | CI pipeline |
| 35 | `build-and-push.yml` + `deploy.yml` | CD pipeline |
| 36 | Admin metrics dashboard (30-day trend charts) | Observability |
| 37 | Flagged query review UI | Admin workflow |
| 38 | System config UI (Super Admin) | Runtime config |
| 39 | Connection pooling tuning (Npgsql, PgBouncer) | Performance at scale |
| 40 | HNSW index parameter tuning | Retrieval quality |

---

## User Review Required

> [!IMPORTANT]
> **Identity Provider:** The architecture assumes an external identity provider (Azure AD, Okta, or custom) that issues JWTs with `userId`, `role`, and `documentScopeIds` claims. For local development, we'll need a strategy — options include:
> 1. A dev-mode JWT bypass middleware that injects test claims
> 2. A lightweight local auth service
> 3. Using a real IdP sandbox (e.g., Auth0 free tier)
>
> **Which approach do you prefer for local development?**

> [!IMPORTANT]
> **Database Migrations Strategy:** The plan uses EF Core Code First migrations. When you're ready to scaffold the first migration, you'll run:
> ```
> dotnet ef migrations add InitialCreate -p LaborPolicy.Infrastructure -s LaborPolicy.Api
> ```
> This requires the API project to be the startup project. Confirm this is acceptable.

## Open Questions

- **OQ-01:** Which identity provider will be used? (Azure AD, Okta, Auth0, custom?) — affects JWT middleware config and local dev strategy.
- **OQ-02:** Department Head scope — per-department or company-wide?
- **OQ-05:** Alert delivery channel — email, dashboard only, or Slack/Teams?
- **OQ-06:** Expected peak concurrent users — affects connection pools and Redis sizing.
- **OQ-CODE-01:** Should integration tests use Testcontainers (real PostgreSQL + Redis in Docker) or in-memory fakes?
- **OQ-CODE-02:** Should there be a shared DTO library / auto-generated TypeScript types from OpenAPI spec?
