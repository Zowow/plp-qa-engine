# 04 — Code Standards

## Tech Stack Summary

| Layer | Technology | Version / Notes |
|---|---|---|
| **Frontend** | Next.js (TypeScript, React) | Tailwind CSS for styling |
| **Backend API** | ASP.NET Core | .NET 8, C# |
| **RAG Orchestration** | Microsoft Semantic Kernel | .NET, embedded in API + worker |
| **Background Jobs** | Hangfire | PostgreSQL-backed job store |
| **Database** | PostgreSQL 16 + pgvector | Entity Framework Core for ORM/migrations |
| **Cache** | Redis 7 | StackExchange.Redis client |
| **Real-time** | SignalR | ASP.NET Core SignalR hub |
| **AI Provider** | OpenAI | text-embedding-3-small, gpt-4o-mini, gpt-4o |
| **PDF Parsing** | PdfPig or iTextSharp | .NET libraries |
| **DOCX Parsing** | OpenXML SDK | .NET |
| **Tokenizer** | tiktoken | gpt-4o-mini compatible encoder |
| **CI/CD** | GitHub Actions + Docker | Build, test, deploy |

## Architecture-Aligned Folder / Module Guidance

### Backend (ASP.NET Core) — Lean Repository-Service
```
src/
├── LaborPolicy.Api/                  # REST API project
│   ├── Controllers/                   # Thin HTTP coordinators (no business logic)
│   ├── Middleware/                     # JWT auth, error handling, rate limiting
│   ├── Models/                        # Request/response DTOs
│   ├── Hubs/                          # SignalR hub
│   └── Program.cs                     # DI registration, pipeline config
├── LaborPolicy.Worker/               # Hangfire worker project
│   ├── Jobs/                          # IngestionJob, MaintenanceJob
│   └── Program.cs
├── LaborPolicy.Core/                 # Shared domain logic (no infrastructure)
│   ├── Domain/                        # Entities, value objects, enums
│   ├── Interfaces/                    # Repository + service abstractions
│   │   ├── Repositories/              # IDocumentRepository, IChunkRepository, etc.
│   │   └── Services/                  # IDocumentIngestionService, IQueryService, etc.
│   └── Constants/                     # System-wide constants
├── LaborPolicy.Infrastructure/       # Data access, external services
│   ├── Data/                          # EF Core DbContext, migrations
│   │   └── Repositories/              # Repository implementations
│   ├── Services/                      # Service implementations (business logic)
│   ├── Cache/                         # Redis cache service
│   ├── AI/                            # Semantic Kernel setup, retrieval, re-ranking, prompts
│   ├── Notifications/                 # SignalR notification service
│   ├── Audit/                         # Audit logging service
│   └── FileStore/                     # File storage abstraction
└── LaborPolicy.Tests/                # Unit + integration tests
    ├── Unit/
    └── Integration/
```

### Frontend (Next.js)
```
src/
├── app/                               # Next.js App Router pages
│   ├── query/                         # Query interface page
│   ├── admin/                         # Admin dashboard pages
│   │   ├── documents/                 # Document management
│   │   ├── flagged/                   # Flagged query review
│   │   ├── metrics/                   # RAG quality metrics
│   │   └── config/                    # System configuration (Super Admin)
│   └── layout.tsx                     # Root layout with auth guard
├── components/                        # Reusable UI components
├── hooks/                             # Custom hooks (SSE, SignalR, auth)
├── lib/                               # API client, utility functions
├── types/                             # TypeScript type definitions
└── styles/                            # Tailwind config, global styles
```

## Naming Conventions

### C# (.NET)
- **Classes**: PascalCase (`QueryController`, `IngestionJob`, `DocumentChunk`)
- **Interfaces**: `I` prefix + PascalCase (`IRetrievalService`, `IAuditLogger`)
- **Methods**: PascalCase, async suffix for async methods (`GetDocumentAsync`, `ProcessIngestionAsync`)
- **Private fields**: `_camelCase` (`_dbContext`, `_cacheService`)
- **Constants**: PascalCase (`DefaultConfidenceThreshold`)
- **Enums**: PascalCase, singular name (`DocumentStatus.Pending`, `QueryOutcome.Abstained`)

### TypeScript (Next.js)
- **Components**: PascalCase (`QueryInput.tsx`, `CitationBlock.tsx`)
- **Hooks**: camelCase with `use` prefix (`useSSEStream`, `useSignalR`)
- **Types/Interfaces**: PascalCase (`QueryResponse`, `DocumentMetadata`)
- **Variables/functions**: camelCase (`submitQuery`, `handleFeedback`)
- **Files**: kebab-case for non-component files (`api-client.ts`, `auth-utils.ts`)

### Database
- **Tables**: snake_case, plural (`documents`, `document_chunks`, `query_audit`)
- **Columns**: snake_case (`document_id`, `chunk_text`, `created_at`)
- **Primary keys**: `{entity}_id` pattern (`document_id`, `chunk_id`, `query_id`)
- **Foreign keys**: reference column name matches target PK (`document_id` FK in `document_chunks`)

## API Contract Conventions
- **REST**: Resource-oriented URLs (`/api/documents`, `/api/query`, `/api/admin/queries/flagged`)
- **HTTP methods**: POST for creation and queries with side effects; GET for reads; DELETE for retirement
- **Status codes**:
  - `200` — successful read
  - `201` — resource created
  - `202` — accepted for async processing (document upload)
  - `400` — validation error (field-level errors in body)
  - `401` — expired or invalid JWT
  - `403` — insufficient role
  - `404` — resource not found
  - `503` — service temporarily unavailable (OpenAI failures)
- **Request/Response format**: JSON; structured error format: `{ "errors": [{ "field": "...", "message": "..." }] }`
- **Streaming**: SSE for query responses; `[DONE]` sentinel for completion; `[ERROR]` for mid-stream failures
- **Authentication**: `Authorization: Bearer {JWT}` on all endpoints except `/health`

## State Management Guidance

### Backend
- **Design pattern**: Lean Repository-Service. See `02-architecture.md` → "Backend Design Pattern" for full rules.
- **Request flow**: Controller → Service → Repository (or DbContext for trivial lookups).
- **Stateless API**: No in-memory session state in the API. All state in PostgreSQL or Redis.
- **JWT claims as request context**: userId, role, documentScopeIds extracted from token per request.
- **Redis for caching only**: Cache misses fall through gracefully; never treat Redis as a source of truth.

### Frontend
- **Server-side auth**: JWT stored in secure HTTP-only cookie; validated server-side in Next.js middleware.
- **Client state**: React state for UI interactions; no global state management library required in Phase 1.
- **SSE state**: Custom hook manages stream lifecycle (connecting → streaming → complete → error).
- **SignalR state**: Custom hook manages connection lifecycle with reconnection logic.

## Error Handling Expectations

### Backend
- **Global exception handler**: ASP.NET Core middleware catches unhandled exceptions → structured JSON error response with trace ID; never expose stack traces to client.
- **Transient external failures**: Polly retry policies for OpenAI calls (3 retries, exponential backoff 1s/2s/4s). After retry exhaustion → `503` with user-friendly message.
- **Validation errors**: Model validation in controllers → `400` with field-level error messages.
- **Auth failures**: Middleware returns `401` / `403` before reaching controller logic.
- **Hangfire job failures**: Caught per-job; status set to `Failed` with reason; retried per policy; permanent failures logged.
- **Non-critical failures**: Audit write failures and SignalR notification failures are logged but do not propagate to the caller.

### Frontend
- **API error handling**: Centralized error handler in API client; role-based redirects for 401/403.
- **Stream errors**: `[ERROR]` event → show partial answer warning + retry option.
- **Network failures**: Connection loss → show reconnection state or manual refresh prompt.

## Testing Expectations

### Backend
- **Unit tests**: All domain logic, services, and pipeline components. Mock external dependencies (OpenAI, PostgreSQL).
- **Integration tests**: Key API endpoints with in-memory database or test PostgreSQL container. Cover:
  - RBAC: positive and negative cases for every role × endpoint combination
  - Document scope filtering: verify unauthorized documents are never returned
  - Abstention logic: verify LLM is not called when confidence < threshold
  - Ingestion pipeline: verify status transitions and chunk creation
- **No testing of framework code**: Don't test ASP.NET Core or EF Core internals.

### Frontend
- **Component tests**: Key UI components (query input, citation block, feedback form, status indicators).
- **Integration/E2E**: Critical user flows (submit query → receive answer → provide feedback).

## Logging Expectations
- **Format**: Structured JSON to stdout.
- **Required fields**: `timestamp`, `level`, `component`, `traceId`, `userId` (where applicable), `documentId` (where applicable), `durationMs`, `outcome`, `errorDetails`.
- **Levels**: Use `Information` for normal flow, `Warning` for degraded modes (Redis down, SignalR failed), `Error` for failures requiring attention.
- **Sensitive data**: Never log raw JWT tokens, full question text (use question hash), or API keys.
- **Per-request traceId**: Generate at request entry; propagate through all log lines for that request/job.

## Security Expectations
- **No secrets in code**: All secrets via environment variables.
- **Input validation**: Server-side validation on all endpoints; client-side validation for UX only.
- **SQL injection prevention**: Parameterized queries via EF Core; no raw string concatenation in SQL.
- **CORS**: Restrict to registered Next.js origin.
- **File upload validation**: Type check (PDF/DOCX), size check (50 MB), content-type verification.
- **Scope enforcement**: Always at SQL level, never post-retrieval.

## Performance Expectations
- **Query path**: p95 ≤ 5s (including retrieval + generation); cache hits < 200ms; first token < 3s.
- **Upload API**: 202 response in < 2s regardless of document size.
- **Database queries**: Use indexes; HNSW for embeddings; tsvector for BM25; avoid N+1 queries in EF Core.
- **Connection pooling**: Npgsql pool max 50 connections; Redis connection multiplexing.
- **Async/await**: All I/O-bound operations must be async; never block threads.

## Rules for Keeping Modules Cohesive
- **Core project**: Domain entities, interfaces (repository + service contracts), constants, and enums only. No infrastructure references. No NuGet packages beyond base .NET types.
- **Infrastructure project**: Repository implementations, service implementations, EF Core DbContext, external service clients, caching. Depends on Core; never on API/Worker.
- **API project**: Controllers (thin), middleware, DI wiring, DTOs. Depends on Core and Infrastructure. Controllers call services, never repositories directly.
- **Worker project**: Hangfire jobs. Depends on Core and Infrastructure. Jobs call services, never repositories directly. Shares no code with API except through Core/Infrastructure.
- **No circular dependencies**: Core → Infrastructure → API/Worker (one direction only).
- **Cross-layer rule**: Controllers and Jobs are entry points that delegate to services. Services contain business logic and coordinate repositories. Repositories own data access. No layer may skip a level.

## Rules to Avoid Shallow Abstractions
- Don't wrap every class in an interface unless it has a testability or swappability need.
- **Do** abstract with a repository: complex data access with scoped queries, vector search, aggregations, bulk operations.
- **Do** abstract with a service interface: business logic consumed by both API controllers and Worker jobs.
- **Do** abstract: external services (OpenAI, file store), cache, notification.
- **Don't** abstract: simple single-line DbContext lookups by PK, DTOs, value objects, extension methods, utilities.
- **Don't** create a generic `IRepository<T>` — each repository interface should define domain-specific methods (e.g., `IChunkRepository.SearchByVectorAsync()`, not `IRepository<Chunk>.GetAllAsync()`).
- An interface should represent a meaningful boundary, not a ceremony.

## Definition of Done for a Code Change
- [ ] Code compiles without warnings.
- [ ] All new public methods have XML doc comments (C#) or JSDoc (TypeScript).
- [ ] Unit tests written and passing for new domain logic.
- [ ] Integration tests updated for affected API endpoints.
- [ ] RBAC enforcement verified (positive + negative cases) for any endpoint changes.
- [ ] Scope filtering verified if retrieval logic is modified.
- [ ] Structured logging added for new operations.
- [ ] Audit events emitted for new state-changing operations.
- [ ] Error handling covers transient failures with retry where applicable.
- [ ] No secrets hardcoded; configuration externalized.
- [ ] Database migrations generated for schema changes.
- [ ] Progress tracker (`06-progress-tracker.md`) updated.

## Assumptions
- Tailwind CSS is the frontend styling framework (per system-architecture.md container table).
- Entity Framework Core is the ORM; Code First migrations.
- Polly is used for retry policies in .NET.
- StackExchange.Redis for Redis client.
- No external test framework specified — assume xUnit for .NET, Jest/React Testing Library for Next.js.

## Open Questions
- Should there be a shared DTO library between API and frontend (e.g., auto-generated TypeScript types from OpenAPI spec)?
- Is there a preferred .NET code analysis / linting tool (e.g., StyleCop, Roslyn analyzers)?
- Should integration tests use Testcontainers for PostgreSQL + Redis, or in-memory fakes?
