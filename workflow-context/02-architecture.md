# 02 — Architecture

## Architecture Summary
Layered, API-first application using a **lean Repository-Service pattern** with a clear separation between presentation (Next.js), orchestration/API (ASP.NET Core), background processing (Hangfire), and data/AI infrastructure (PostgreSQL + pgvector, Redis, OpenAI). The backend follows **Controller → Service → Repository** flow: controllers are thin HTTP coordinators, services contain business logic, and repositories encapsulate data access for complex queries. The RAG pipeline is a first-class architectural concern orchestrated via Microsoft Semantic Kernel. Async document ingestion, real-time UI updates via SignalR, and semantic caching are core design decisions.

## Major Components / Containers

| Container | Technology | Responsibility |
|---|---|---|
| **Next.js Web App** (`laborpolicy-ui`) | TypeScript, React, Next.js, Tailwind CSS | Browser UI: query interface, admin dashboard, document management, SSE + SignalR consumers |
| **ASP.NET Core API** (`laborpolicy-api`) | ASP.NET Core (.NET 8), C# | REST API, JWT middleware, RBAC, query coordination, SSE streaming gateway, SignalR hub |
| **Background Worker** (`laborpolicy-worker`) | Hangfire, ASP.NET Core worker, C# | Document ingestion pipeline, nightly maintenance, RAG evaluation |
| **PostgreSQL + pgvector** (`laborpolicy-db`) | PostgreSQL 16, pgvector, EF Core migrations | Document records, chunks + embeddings, audit logs, metrics, Hangfire job store |
| **Redis** | Redis 7 (alpine) | Semantic response cache (question + scope hash → answer + citations) |
| **OpenAI** | External API | text-embedding-3-small (embeddings), gpt-4o-mini / gpt-4o (generation + evaluation) |

## Component Responsibilities

### Query Controller (ASP.NET Core API)
- Receives `POST /api/query`, validates JWT, normalizes question, checks Redis cache, dispatches to retrieval/generation pipeline, returns SSE stream.
- **Critical path** — if unavailable, all queries fail. Health checks and restart policies mandatory.
- Degraded mode: Redis unavailable → falls through to live retrieval.

### Ingestion Controller (Background Worker)
- Executes ingestion pipeline: file retrieval → parsing (PDF via PdfPig/iTextSharp, DOCX via OpenXML) → semantic chunking → embedding via OpenAI → pgvector write.
- Updates document status at each stage (`Pending` → `Processing` → `Completed` / `Failed`).
- Idempotent: re-enqueued jobs delete existing chunks before re-processing.

### Auth Middleware (ASP.NET Core API)
- Validates JWT: signature (JWKS), expiry, issuer, audience, required claims (userId, role, documentScopeIds).
- Rejects expired → `401`; insufficient role → `403`.
- JWKS keys cached; grace period fallback if identity provider unreachable.

### Retrieval Service (Semantic Kernel)
- Embeds query via OpenAI text-embedding-3-small.
- Executes hybrid retrieval: dense pgvector cosine similarity + BM25 full-text search, both scoped to authorized `documentScopeIds`.
- Returns raw candidate sets to Re-ranking Service.

### Re-ranking Service (Semantic Kernel)
- Merges dense + keyword results via Reciprocal-Rank Fusion (RRF), k=60.
- Produces final ranked list; top-K (default 5) forwarded to Confidence Threshold Evaluator.

### Confidence Threshold Evaluator (Semantic Kernel)
- Reads cosine similarity of top-1 RRF-ranked chunk.
- Below threshold (default 0.75) → abstention signal (no LLM call).
- Empty result set → defaults to abstention.

### Prompt Builder (Semantic Kernel)
- Constructs system prompt (grounding instruction + abstention fallback) + context block (top-K chunks with metadata) + user question.
- Truncation fallback: removes lowest-ranked chunks if prompt exceeds token limit.

### Citation Formatter (Semantic Kernel)
- Extracts document name, section, page from chunk metadata.
- Assembles structured citations array appended to SSE response.
- Missing citation metadata → answer delivered with `citations_incomplete` flag.

### Evaluation Service (Background Worker)
- Nightly: samples ≤ 50 answered queries → reconstructs query-context-answer triples → OpenAI LLM-as-judge scoring (faithfulness, context recall, answer relevance).
- Writes scores to `rag_evaluation_metrics`.

### Job Orchestrator (Background Worker)
- Nightly 01:00 PST: document expiry → status update → embedding cleanup → cache invalidation → evaluation trigger → threshold comparison → alert generation.
- Idempotent; partial runs are safe.

### Notification Service
- Publishes SignalR events: ingestion started/completed/failed, maintenance completed, quality alerts.
- Non-critical: dropped events don't affect data integrity; admin can refresh dashboard.

### Audit Logging Service
- Writes immutable records to `audit_events` for all significant events.
- Write failures logged but don't block primary operations.
- Persistent failures trigger high-priority alert.

## Backend Design Pattern: Lean Repository-Service

**Pattern**: Controller → Service → Repository (where justified)

The backend uses a pragmatic Repository-Service pattern. Not every entity gets a repository — only data access with meaningful query logic is abstracted.

### Layer Responsibilities

| Layer | Responsibility | Example |
|---|---|---|
| **Controller** | HTTP concerns only: receive request, validate input shape, call service, return response. No business logic. | `QueryController`, `DocumentController` |
| **Service** | Business logic, orchestration, rule enforcement. Calls repositories for data access and other services for coordination. | `DocumentIngestionService`, `QueryService`, `FeedbackService` |
| **Repository** | Data access encapsulation for complex queries. Owns EF Core/pgvector/SQL logic. Returns domain entities or projections. | `IDocumentRepository`, `IChunkRepository`, `IAuditRepository` |

### Request Flow
```
HTTP Request → Controller (validate, map DTO) → Service (business logic, rules) → Repository (data access) → PostgreSQL/pgvector
                                                                                  → External Service (OpenAI, Redis, SignalR)
```

### Which Data Access Gets a Repository

| Repository | Justification |
|---|---|
| `IDocumentRepository` | Scoped queries by role, status transitions, metadata filtering, bulk operations |
| `IChunkRepository` | pgvector dense search, BM25 full-text search, scoped retrieval, bulk deletes on retirement |
| `IAuditRepository` | Append-only event writes, compliance queries with filters, immutability enforcement |
| `IFeedbackRepository` | Flagged query queries with joins, feedback writes with ownership validation |
| `IMetricsRepository` | Evaluation metric writes, rolling average computations, 90-day history queries |

### What Skips the Repository (Use DbContext Directly in Service)
- Simple lookups by primary key (`dbContext.Documents.FindAsync(id)`)
- `system_config` reads/writes (one-liner key-value lookups)
- Any query that is a single-line EF Core call with no business-relevant filtering

### Rules
- Controllers must never call repositories directly — always go through a service.
- Services may call multiple repositories within a single operation.
- Repositories must not call other repositories — that coordination belongs in the service layer.
- Repositories return domain entities or simple projections, never HTTP-specific DTOs.
- Repository interfaces live in `LaborPolicy.Core/Interfaces/`; implementations live in `LaborPolicy.Infrastructure/Data/`.
- Semantic Kernel pipeline components (RetrievalService, Re-ranking, Prompt Builder) call `IChunkRepository` for data access but are not themselves "services" in the Repository-Service sense — they are RAG pipeline components coordinated by Semantic Kernel.

## Core Runtime Flows

### Query Flow
1. `POST /api/query` → JWT validation → question normalization → Redis cache check
2. Cache miss → embed query → hybrid retrieval (dense + BM25, scoped) → RRF re-rank → top-K selection
3. Confidence check: below 0.75 → abstain (no LLM call); above → prompt assembly
4. LLM call (gpt-4o-mini or gpt-4o if escalated) → SSE streaming → citation formatting
5. Cache write (TTL 1 hour) → observability log → audit log

### Ingestion Flow
1. `POST /api/documents/upload` → JWT + RBAC → validate metadata → store file → DB record `Pending` → `202 Accepted`
2. Hangfire job → `Processing` → parse (PDF/DOCX) → semantic chunk (400-600 tokens) → embed (text-embedding-3-small, 3 retries) → pgvector write → `Completed`
3. SignalR notification → audit log

### Maintenance Flow (Nightly 01:00 PST)
1. Detect expired/retired/stuck documents → update status → delete embeddings → invalidate cache
2. RAG evaluation: sample 50 queries → LLM-as-judge scoring → write metrics
3. Threshold check: faithfulness < 0.85 for 3 nights → escalate model → alert admins

## Data Architecture Summary

### PostgreSQL Tables
| Table | Purpose |
|---|---|
| `documents` | Document metadata, status, scope, upload info |
| `document_chunks` (pgvector) | Chunk text, embeddings `vector(1536)`, positional metadata; HNSW index (m=16, ef_construction=64) |
| `query_audit` | Every query event: question, outcome, chunks used, answer, latency, model |
| `feedback` | User ratings + comments, flagged-for-review status |
| `rag_evaluation_metrics` | Nightly RAG scores, escalation flags |
| `alerts` | Quality degradation and system alerts |
| `audit_events` | Immutable event log for all system actions |
| `system_config` | Runtime config: confidence threshold, active model, escalation state |

### Redis
- Key pattern: `query:v1:{sha256(normalized_question + scope_hash)}`
- Value: JSON blob (answer text + citations array)
- TTL: 1 hour (configurable)
- Eviction: LRU
- Loss acceptable (cache-only)

## RAG Architecture Summary
- **Parsing**: PdfPig/iTextSharp for PDF, OpenXML SDK for DOCX; page number tracking, section header detection
- **Chunking**: Paragraph-aware, 400-600 tokens (tiktoken), sentence-boundary splits, 10% overlap
- **Embedding**: text-embedding-3-small → 1,536-dim vectors
- **Retrieval**: Hybrid — dense cosine similarity + BM25 full-text, both SQL-scoped
- **Re-ranking**: RRF (k=60), top-K=5
- **Confidence**: Top-1 cosine score vs. threshold (0.75)
- **Abstention**: Below threshold → structured response, no LLM call
- **Generation**: gpt-4o-mini (default) / gpt-4o (escalated), streamed via SSE
- **Grounding**: System prompt forbids parametric knowledge; second-layer ABSTAIN token detection
- **Citation**: Structured JSON from chunk metadata; minimum 1 citation per non-abstained answer
- **Evaluation**: Nightly LLM-as-judge on 50-query sample; faithfulness, context recall, answer relevance

## Security and RBAC Summary
- **Authentication**: JWT validation (signature, expiry, issuer, audience, claims) on all endpoints except `/health`
- **Authorization**: Two levels:
  1. Endpoint-level: ASP.NET Core policy-based role checks
  2. Data-level: `documentScopeIds` from JWT → SQL `WHERE document_id = ANY(scope_ids)`
- **Rate limiting**: 60 req/min (employees), 120 req/min (admins)
- **File size limit**: 50 MB per upload
- **CORS**: Next.js origin only
- **Secrets**: Environment variables; managed via GitHub Actions Secrets → Docker runtime injection
- **Least privilege**: Separate PostgreSQL users for API and worker with minimal grants
- **Grounding as injection defense**: LLM instructed to answer only from context

## Caching Strategy
- **Semantic cache**: Redis, keyed by `sha256(normalized_question + scope_hash)`
- **Scope isolation**: Different scope hashes prevent cross-role cache serving
- **Invalidation**: Document retirement → targeted cache key purge; nightly full scope flush for retired documents
- **Failure mode**: Redis down → cache miss → live retrieval (non-fatal)

## Background Jobs Strategy
- **Engine**: Hangfire with PostgreSQL-backed job store
- **Ingestion jobs**: Enqueued on upload; durable across process restarts
- **Retry policy**: 3 retries at 1m, 5m, 15m intervals (exponential backoff)
- **Transient vs. permanent**: OpenAI 429/5xx → retry; parsing errors → immediate `Failed`
- **Nightly cron**: 01:00 PST — maintenance, evaluation, alerting
- **Job cleanup**: Completed jobs 24h retention, failed jobs 7d

## Observability Summary
- **Logs**: Structured JSON to stdout (timestamp, level, component, traceId, userId, durationMs, outcome)
- **Metrics** (PostgreSQL + dashboard): query rate, cache hit rate, abstention rate, p50/p95 latency, ingestion rate/failures, maintenance stats
- **Traces**: Per-request `traceId` in logs (no distributed tracing in Phase 1)
- **Business telemetry**: Abstention rate by topic, top-10 query terms, flagged query count, per-document query hit count
- **RAG evaluation**: Nightly faithfulness, context recall, answer relevance with 30-day trend chart
- **Alerts**: Faithfulness < 0.85 (3 nights) → escalation; context recall < 0.75 → alert; answer relevance < 0.75 → alert

## Deployment Summary
- **Environments**: Development (Docker Compose), Staging (single-server Docker), Production (single/multi-server Docker)
- **Docker images**: `laborpolicy-ui`, `laborpolicy-api`, `laborpolicy-worker`, `laborpolicy-db`, plus `redis:7-alpine`
- **CI/CD**: GitHub Actions — `ci.yml` (PR checks) → `build-and-push.yml` (main → build + push) → `deploy.yml` (release → deploy with migration)
- **Promotion**: main → Staging (auto) → approval gate → Production
- **Configuration**: All environment-specific values externalized to env vars
- **Networking**: Next.js exposed via reverse proxy (443/TLS); all other containers on internal Docker network

## Non-Functional Requirements
| Requirement | Target |
|---|---|
| p95 query latency | ≤ 5 seconds |
| Cache hit response | < 200ms |
| First token (cache miss) | < 3 seconds |
| Upload API response | < 2 seconds (202 Accepted) |
| Nightly job duration | < 60 minutes |
| Concurrent users | < 200 (Phase 1) |
| Metric retention | 90 days minimum |
| Audit retention | Indefinite |

## Technical Invariants (Must Never Be Violated)
1. **Abstention is never bypassed** — no fallback to LLM parametric knowledge.
2. **Scope is enforced at SQL level** — never post-retrieval filtering.
3. **Audit records are append-only** — no update or delete path.
4. **Citations are required** — every non-abstained answer has ≥ 1 structured citation.
5. **Secrets are never in code or images** — always environment variables.
6. **Cache never crosses scope boundaries** — scope hash in cache key prevents cross-role serving.
7. **Ingestion is always async** — API never blocks on embedding/parsing.
8. **Chunk sets are always complete** — partial ingestion states never persist to query availability; re-ingestion deletes all chunks first.

## Assumptions
- Single PostgreSQL instance handles both relational + vector data (AS-01).
- External identity provider with JWT claims: userId, role, documentScopeIds (AS-02).
- text-embedding-3-small → 1,536 dimensions; model change requires re-embedding (AS-03).
- Hangfire shares PostgreSQL instance (AS-04).
- BM25 via PostgreSQL `tsvector`/`tsquery`; true BM25 may need `pg_bm25` extension (AS-05).
- < 200 concurrent users; 50 max PostgreSQL connections (AS-06).
- Local file store for raw documents (AS-07).
- HNSW index params (m=16, ef_construction=64, ef_search=40) are baseline; tuning required (AS-08).
- All source docs are digital PDFs; no OCR (AS-09).
- 01:00 PST is low-activity window (AS-10).

## Open Questions
- **OQ-01:** Identity provider specifics (Azure AD? Okta? Custom?) — affects JWT middleware config.
- **OQ-02:** Department Head scope granularity — per-department or company-wide?
- **OQ-05:** Alert delivery channel — email, dashboard only, or Slack/Teams?
- **OQ-06:** Peak concurrent user count — affects connection pools, Redis sizing, SignalR backplane.
