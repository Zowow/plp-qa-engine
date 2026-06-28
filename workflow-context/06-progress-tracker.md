# 06 — Progress Tracker

## Current Project Status
**Planning Complete / Build Not Started**

No implementation code has been written. Source documents (`artifacts.md` and `system-architecture.md`) are finalized. Workflow context files are generated and ready. The project is ready for the first implementation slice.

---

## Completed Decisions

| # | Decision | Rationale | Date |
|---|---|---|---|
| D-01 | Hybrid retrieval (dense + BM25) over dense-only | Philippine labor law contains exact statutory terms that BM25 captures better than dense embeddings alone | Pre-build |
| D-02 | Async ingestion via Hangfire over synchronous | Embedding calls are slow and failure-prone; async with durable retry gives better UX and reliability | Pre-build |
| D-03 | Abstention over always-answer | Hallucinated policy answers create legal and HR liability; abstention is safer | Pre-build |
| D-04 | Semantic caching in Redis | Repetitive SME/BPO queries (13th month, leave, overtime) are highly cacheable; reduces cost and latency | Pre-build |
| D-05 | pgvector (self-hosted) over managed vector DB | Reduces vendor cost; single DB to operate; SQL scope filtering is trivial with WHERE clause | Pre-build |
| D-06 | SSE streaming over non-streaming | 5-10s generation time is too long without progressive feedback; SSE provides responsive UX | Pre-build |
| D-07 | RRF for re-ranking over cross-encoder | Simpler implementation; no additional model dependency; adequate for Phase 1 document volume | Pre-build |

---

## Active Epics

| Epic | Status | Notes |
|---|---|---|
| **Epic 1: Document Management** | Not Started | US-01, US-02, US-03 |
| **Epic 2: AI Query Interface** | Not Started | US-04, US-05, US-06, US-07 |
| **Epic 3: Authentication & Authorization** | Not Started | US-08, US-09 |
| **Epic 4: Observability & RAG Quality** | Not Started | US-10, US-11, US-12 |

---

## Next Recommended Vertical Slices

These slices are ordered by dependency and priority. Each slice is designed to be completable in a single session and independently testable.

### Foundation Slices (Do First)

| # | Slice | Description | Dependencies | User Stories |
|---|---|---|---|---|
| **S-01** | **Project scaffolding** | Create solution structure: `LaborPolicy.Api`, `LaborPolicy.Worker`, `LaborPolicy.Core`, `LaborPolicy.Infrastructure`, `LaborPolicy.Tests`. Set up Docker Compose with PostgreSQL + pgvector, Redis. Configure EF Core with initial DbContext (empty). | None | — |
| **S-02** | **JWT auth middleware** | Implement JWT validation middleware in ASP.NET Core. Validate signature, expiry, issuer, audience. Extract userId, role, documentScopeIds from claims. Add `/health` endpoint (unauthenticated). Write integration tests for valid/expired/missing token. | S-01 | US-08 |
| **S-03** | **RBAC policy enforcement** | Add ASP.NET Core policy-based authorization for role checks. Define policies: `RequireHRAdminOrSuperAdmin`, `RequireAdminAccess`, `AllowAllAuthenticated`. Write negative test cases (Employee → admin endpoint → 403). | S-02 | US-08 |
| **S-04** | **Document entity + upload endpoint** | Create `documents` table (EF Core migration). Implement `POST /api/documents/upload` — validate file type (PDF/DOCX), metadata fields, size limit. Store file to file store. Write DB record with status `Pending`. Return `202 Accepted` with documentId. Write tests. | S-03 | US-01 |

### Core RAG Slices

| # | Slice | Description | Dependencies | User Stories |
|---|---|---|---|---|
| **S-05** | **Document ingestion pipeline** | Implement Hangfire background job for document ingestion: parse PDF/DOCX → semantic chunking (400-600 tokens) → embed via OpenAI → write to pgvector. Update document status through lifecycle. Include retry policy for OpenAI transient failures. | S-04 | US-01, US-02 |
| **S-06** | **SignalR ingestion notifications** | Set up SignalR hub. Publish status change events (Processing, Completed, Failed) from ingestion job. Connect Next.js admin UI to receive real-time updates. | S-05 | US-02 |
| **S-07** | **Query endpoint with hybrid retrieval** | Implement `POST /api/query` — normalize question, embed query, execute dense + BM25 hybrid retrieval scoped to JWT documentScopeIds, apply RRF re-ranking, return top-K chunks. No LLM call yet — return raw ranked chunks for validation. | S-02, S-05 | US-04, US-09 |
| **S-08** | **Confidence threshold + abstention** | Add Confidence Threshold Evaluator. If top-1 score < 0.75 → return structured abstention response. If above → forward to Prompt Builder. Write tests for both paths. Verify LLM is never called on abstention. | S-07 | US-04, US-06 |
| **S-09** | **LLM generation with SSE streaming** | Implement Prompt Builder, OpenAI gpt-4o-mini call with streaming, SSE response to client. Add grounding system prompt. Implement Citation Formatter. End-to-end: query → retrieval → confidence check → LLM → streamed answer + citations. | S-08 | US-04, US-05 |

### Caching & Feedback Slices

| # | Slice | Description | Dependencies | User Stories |
|---|---|---|---|---|
| **S-10** | **Redis semantic caching** | Implement cache lookup before retrieval (key = sha256(question + scope_hash)). Cache write after successful LLM response. TTL = 1 hour. Verify scope isolation (different roles don't share cache). Graceful degradation when Redis is down. | S-09 | US-04 |
| **S-11** | **Audit logging** | Implement Audit Logging Service. Write audit records for: document upload, ingestion status changes, query events (answered/abstained), all with actor identity, timestamp, entity reference. | S-09 | US-01, US-04 |
| **S-12** | **User feedback endpoint** | Implement `POST /api/query/{queryId}/feedback`. Validate ownership (user who received the answer). Write feedback record. Flag thumbs-down for admin review. | S-11 | US-07 |

### Admin & Maintenance Slices

| # | Slice | Description | Dependencies | User Stories |
|---|---|---|---|---|
| **S-13** | **Document retirement** | Implement `DELETE /api/documents/{id}` for HR Admin/Super Admin. Update status to `Retired`. Delete pgvector embeddings. Invalidate Redis cache for affected scopes. RBAC enforcement. | S-10, S-11 | US-03 |
| **S-14** | **Admin dashboard — ingestion status** | Build admin dashboard page in Next.js showing document list with status, uploader, timestamps. Connect SignalR for real-time updates. HR Admin sees own docs; Super Admin sees all. | S-06 | US-10 |
| **S-15** | **Admin dashboard — flagged queries** | Build flagged query review page. Show question, answer, citations, feedback. Admin actions: reviewed, dismissed, escalated. | S-12 | Flow 5 (Admin Review) |
| **S-16** | **Nightly maintenance job** | Implement Hangfire cron job: document expiry, embedding cleanup, cache invalidation. | S-13 | Flow 3 |
| **S-17** | **RAG evaluation + metrics dashboard** | Implement Evaluation Service: sample 50 queries, LLM-as-judge scoring. Write to `rag_evaluation_metrics`. Build metrics view in admin dashboard. Implement model escalation logic. | S-16 | US-11, US-12 |

### Frontend Polish Slices

| # | Slice | Description | Dependencies | User Stories |
|---|---|---|---|---|
| **S-18** | **Query UI with SSE streaming** | Build Next.js query interface: input, progressive answer rendering, citation display, abstention card (visually distinct), feedback prompt. | S-09 | US-04, US-05, US-06 |
| **S-19** | **Document upload UI** | Build upload page: file picker, metadata form, validation, submission, real-time status via SignalR. | S-06 | US-01, US-02 |
| **S-20** | **System configuration UI** | Build Super Admin config page: edit confidence threshold, view active model, escalation status. | S-17 | — |

---

## Blockers
None at this time.

---

## Risks

| Risk | Mitigation |
|---|---|
| Identity provider not specified (OQ-01) | May need mock JWT issuer for development; finalize before Phase 2 |
| Department Head scope ambiguity (OQ-02) | Implement company-wide access as default; add per-department filter later if needed |
| Mixed-language retrieval accuracy (OQ-03) | Test Filipino-language queries during S-07; may need tag augmentation at ingestion |
| pgvector HNSW tuning (AS-08) | Baseline params sufficient for Phase 1 volume; tune after initial deployment data |

---

## Tech Debt Notes
None yet — build not started.

---

## Deferred Items

| Item | Reason |
|---|---|
| Object storage (S3/Blob) migration | Not required for Phase 1; local file store sufficient |
| Document versioning | Retire-and-replace workflow used for Phase 1 |
| OCR for scanned PDFs | Not in scope; all source docs assumed digital |
| Distributed tracing / external APM | Phase 1 uses traceId in structured logs only |
| Mobile-optimized responsive design | Desktop and tablet only for Phase 1 |
| PgBouncer connection pooling | Not needed below 200 concurrent users |
| Redis Cluster / SignalR backplane | Not needed for single-server Phase 1 |

---

## Questions Needing Human Input
- **OQ-01:** Identity provider details — needed before S-02 (JWT middleware) can be finalized for production; mock issuer sufficient for development.
- **OQ-02:** Department Head scope — per-department or company-wide? Affects document scope filtering in S-07.
- **OQ-03:** Answer language — match query language or always English? Affects Prompt Builder in S-09.
- **OQ-04:** Max document size — affects Hangfire job timeout config in S-05.
- **OQ-05:** Alert delivery channel — affects Notification Service in S-16/S-17.
- **OQ-06:** Peak concurrent users — affects connection pool and cache sizing decisions.
- **OQ-07:** Document versioning — deferred to post-Phase 1 unless required.

---

## Change Log

| Date | Session | Changes | Agent |
|---|---|---|---|
| 2026-06-27 | Initial Setup | Generated 6 workflow context files from `artifacts.md` and `system-architecture.md`. No implementation code written. Progress tracker initialized with recommended slices. | AI Workflow Architect |
