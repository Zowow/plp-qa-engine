# system-architecture.md — Philippine Labor Policy Q&A Engine

---

## 1. Architecture Summary

**System Purpose:**
The Philippine Labor Policy Q&A Engine is an internal AI assistant that allows employees, department heads, and HR admins at Philippine SMEs and BPOs to ask natural-language questions about labor law and company policy. The system answers exclusively from a curated set of ingested documents — including the DOLE Labor Code, RA 11210, RA 8187, RA 8972, and uploaded company handbooks — and returns structured, cited responses or a structured abstention when no applicable policy exists.

**Architectural Style:**
The system is a layered, API-first application with a clear separation between the presentation layer, the orchestration and API layer, the background processing layer, and the data and AI infrastructure layer. The RAG pipeline is a first-class architectural concern, not a plugin. Asynchronous document ingestion runs in a dedicated background job processor. Real-time UI updates are delivered via WebSockets (SignalR). Semantic caching reduces repeated LLM calls. The architecture is built for SME and BPO operational constraints: moderate infrastructure cost, containerized deployment, and maintainable administration.

**Core Runtime Building Blocks:**
- Next.js (TypeScript/React) — browser client and server-side rendering shell
- ASP.NET Core — REST API, authorization enforcement, query coordination, streaming gateway
- Hangfire — durable background job processing for document ingestion and nightly maintenance
- Microsoft Semantic Kernel (.NET) — RAG pipeline orchestration (retrieval, re-ranking, prompt construction, evaluation)
- PostgreSQL with pgvector — relational operational data and vector embedding storage
- Redis — semantic response caching
- SignalR — real-time push notifications to the admin UI
- OpenAI — embedding generation (text-embedding-3-small) and answer generation (gpt-4o-mini, with escalation to gpt-4o)
- Docker + GitHub Actions — containerized packaging and CI/CD delivery

**Why This Architecture Fits:**
Hybrid retrieval over pgvector gives accurate recall for both semantic queries (dense search) and exact Philippine labor law terminology (BM25 keyword). Abstention logic prevents hallucinated policy answers — a critical correctness requirement in a regulatory context. Async ingestion prevents large documents from blocking the UI. Hangfire provides durable retry semantics for a process that calls an external paid API (OpenAI embeddings). SignalR makes the admin experience responsive without polling. Redis caching reduces cost and latency for repeated employee queries about common topics (e.g., 13th month computation, maternity leave).

---

## 2. Architecture Goals and Constraints

**Functional Goals:**
- Accept PDF and DOCX policy documents from HR Admins, parse and embed them asynchronously, and make them available for vector retrieval within the same session (after job completion).
- Answer natural-language labor law and policy questions with citations grounded exclusively in the uploaded document set.
- Enforce RBAC at the retrieval level so that employees cannot access HR-scoped or department-restricted documents.
- Return a structured abstention response when retrieval confidence is below the configured threshold.
- Provide HR Admins and Super Admins with a real-time dashboard for ingestion status, flagged queries, and RAG quality metrics.

**Non-Functional Goals:**
- p95 query response latency of 5 seconds or less under representative concurrent load for answered queries (including retrieval, re-ranking, and LLM streaming).
- Document ingestion API response of 2 seconds or less (202 Accepted) regardless of document size.
- Nightly maintenance jobs completing within 60 minutes with no impact on query availability.
- System must remain queryable even if the nightly job fails; the job is isolated from the query path.

**Reliability Expectations:**
- The RAG query path must tolerate transient OpenAI API errors using retry-with-backoff, with a graceful degraded response (not a 500 error) if retries are exhausted.
- Hangfire job persistence ensures that ingestion jobs survive API process restarts.
- Redis is a performance optimization, not a reliability dependency; cache misses fall through to live retrieval.

**Latency Expectations:**
- Semantic cache hits: under 200ms total response time.
- Cache miss with retrieval and gpt-4o-mini generation: first token within 3 seconds, full answer within 10 seconds for most queries.

**Security Expectations:**
- All API calls require a valid JWT with role and scope claims.
- Document scope filtering is applied at the SQL/pgvector query level; out-of-scope documents are never loaded into memory for unauthorized callers.
- All secrets (OpenAI API key, database connection strings, Redis connection) are externalized to environment variables and managed through the deployment secret store.

**Compliance and Policy Constraints:**
- The system is internal-use only and must not expose any employee query data or policy document contents externally.
- Every query and feedback event must produce an immutable audit log entry.
- RAG evaluation metrics must be retained for 90 days minimum to support quality review and governance.

**Build-vs-Operate Tradeoffs:**
- The team builds and operates all application layers (Next.js, ASP.NET Core, Hangfire) as Docker containers. OpenAI is consumed as a managed external service.
- PostgreSQL with pgvector is self-hosted in a container, accepting the operational responsibility for backup, vacuum, and index maintenance in exchange for avoiding a managed vector database subscription cost.
- Redis is self-hosted in a container; data loss on Redis restart is acceptable because it is a cache with a defined TTL.

---

## 3. System Context

**Primary Users:**
- **Employees** — query the assistant for labor law and policy information. Read-only. Scoped to employee-accessible documents.
- **Department Heads** — query the assistant with broader document access. Read-only. Cannot upload.
- **HR Admins** — upload and manage policy documents, view ingestion status, access the observability dashboard, review flagged queries.
- **Super Admins** — platform governors with full access to all documents, all query logs, all metrics, and system configuration.

**External Systems:**
- **OpenAI API** — consumed for embedding generation (text-embedding-3-small) and answer generation (gpt-4o-mini or gpt-4o). The system is fully dependent on OpenAI availability for ingestion and query paths. Transient failures are handled by retry-with-backoff.

**Identity Provider:**
- An external identity provider (e.g., Azure AD, Okta, or a custom auth service) issues JWTs containing user ID, role, and document scope claims. The ASP.NET Core API validates these tokens at the middleware level. The system does not manage user accounts or issue tokens itself.

**Document Sources:**
- Documents are uploaded manually by HR Admins and Super Admins via the Next.js UI. There is no automated feed from DOLE or any regulatory body. The initial document set (DOLE Labor Code, RA 11210, RA 8187, RA 8972, and company handbooks) is loaded during deployment setup.

**Downstream Observability / Alerting:**
- Metric alert records are written to PostgreSQL and exposed in the admin dashboard. External alerting (email or integration with Slack/Teams) is dispatched by the Notification Service within the application. No external APM or log aggregation platform is mandated in Phase 1, but structured logs are emitted in JSON format for future integration.

---

## 4. Container Architecture

| Container / Service | Responsibility | Technology | Inputs | Outputs | Scales With |
|---|---|---|---|---|---|
| **Next.js Web App** | Browser UI — query interface, admin dashboard, document management, real-time status updates | TypeScript, React, Next.js, Tailwind CSS | User interactions, SSE streams from API, SignalR events | HTTP requests to ASP.NET Core API, SSE subscription | Concurrent user sessions; horizontal via additional instances behind a load balancer |
| **ASP.NET Core API** | REST API — authentication, RBAC enforcement, query coordination, streaming gateway, document upload receipt | ASP.NET Core (.NET 8), C# | HTTP requests from Next.js, JWTs from identity provider | Hangfire job enqueue, SSE streams to client, SignalR hub events, PostgreSQL reads/writes, Redis lookups | Request concurrency; horizontal with sticky session or stateless design |
| **Background Job Processor** | Durable background jobs — document ingestion pipeline, nightly maintenance, RAG evaluation | Hangfire, ASP.NET Core worker, C# | Hangfire job queue (PostgreSQL-backed), file store | pgvector writes, PostgreSQL status updates, SignalR notifications, OpenAI API calls | Job queue depth; horizontal with additional Hangfire workers |
| **Semantic Kernel Orchestration Layer** | RAG pipeline — retrieval, re-ranking, prompt construction, LLM invocation, citation assembly, evaluation | Microsoft Semantic Kernel (.NET), C# | Query text + document scope, OpenAI API responses | Ranked chunks, assembled prompt, LLM response stream, evaluation scores | Embedded within API and background worker processes; scales with those containers |
| **PostgreSQL + pgvector** | Persistent storage — document records, chunk metadata, vector embeddings, audit logs, evaluation metrics, Hangfire job store | PostgreSQL 16 with pgvector extension, Entity Framework Core | Writes from API and background worker | Reads for retrieval, audit, metrics, job state | Data volume; vertical scaling first, read replicas for reporting if needed |
| **Redis Cache** | Semantic response cache — stores recent answered query results keyed by normalized question + scope hash | Redis 7 | Cache lookup requests from API | Cached response (hit) or miss signal | Cache miss rate; single instance sufficient for Phase 1; Redis Cluster if horizontal scale needed |
| **SignalR Hub** | Real-time push notifications — ingestion status updates, job completion/failure events, quality alerts | ASP.NET Core SignalR | Events from Hangfire background worker via internal service | WebSocket or long-poll push to connected Next.js clients | Concurrent admin connections; SignalR backplane (Redis) required if API scales horizontally |
| **OpenAI Services** | Embedding generation and answer generation | OpenAI API (text-embedding-3-small, gpt-4o-mini, gpt-4o) | Embedding requests, chat completion prompts | Dense vectors, streamed token completions | External; governed by OpenAI rate limits and token quotas |
| **CI/CD Runtime** | Build, test, and deploy pipeline | GitHub Actions, Docker | Source commits to main/release branches | Docker images pushed to registry, container deployments to target environments | Build concurrency; GitHub Actions runners |

---

## 5. Component Responsibilities

### Query Controller (ASP.NET Core API)

**Responsibility:** Receives `POST /api/query` requests, validates JWT, normalizes the question, dispatches to the retrieval and generation pipeline, and returns the SSE stream to the caller.

**Inbound Dependencies:** Next.js UI (HTTP), JWT Middleware (token claims), Redis (cache lookup).

**Outbound Dependencies:** Retrieval Service (Semantic Kernel), Redis (cache write on hit), Audit Logging Service, PostgreSQL (audit write).

**Failure Impact:** If the Query Controller is unavailable, all user queries fail. This is the critical path; it must have health checks and restart policies. A degraded mode (Redis unavailable) falls through to live retrieval without caching.

---

### Ingestion Controller (Background Worker)

**Responsibility:** Executes the document ingestion pipeline: file retrieval, parsing (PDF/DOCX), semantic chunking, embedding generation, and pgvector storage. Updates document status in PostgreSQL at each stage.

**Inbound Dependencies:** Hangfire job queue, file store.

**Outbound Dependencies:** OpenAI text-embedding-3-small (embedding), pgvector (chunk write), PostgreSQL (status update), Notification Service (SignalR event), Audit Logging Service.

**Failure Impact:** If the Ingestion Controller fails mid-job, the document remains in `Processing` status. The nightly maintenance job detects stuck-processing documents and flags them. Hangfire retry policy re-enqueues the job for transient failures. Permanent failures (parsing errors, unsupported formats) set status to `Failed` and notify the admin.

---

### Auth Middleware (ASP.NET Core API)

**Responsibility:** Validates every inbound JWT: signature, expiry, issuer, and required claims (user ID, role, document scope). Rejects expired tokens with `401` and tokens with insufficient role claims with `403`.

**Inbound Dependencies:** Identity provider JWKS endpoint (for key verification; fetched and cached).

**Outbound Dependencies:** None (stateless verification from claims).

**Failure Impact:** If JWKS fetch fails (identity provider unreachable), the middleware falls back to the cached signing keys for a configurable grace period. If grace period expires, all authenticated endpoints return `503` until keys are refreshed.

---

### Retrieval Service (Semantic Kernel)

**Responsibility:** Accepts a normalized query and authorized document scope. Embeds the query, executes hybrid retrieval (dense pgvector search + BM25 keyword search), and returns the raw ranked candidates to the Re-ranking Service.

**Inbound Dependencies:** Query Controller (query text + scope), OpenAI text-embedding-3-small (query embedding), pgvector (vector search + BM25 text search).

**Outbound Dependencies:** Re-ranking Service.

**Failure Impact:** If OpenAI embedding fails after retries, the query fails with a `503` response. pgvector query failure returns a `503`. Both cases are logged and audited.

---

### Re-ranking Service (Semantic Kernel)

**Responsibility:** Merges the dense and keyword retrieval result sets using reciprocal-rank fusion (RRF) and produces a final ranked list of chunks ordered by combined relevance score.

**Inbound Dependencies:** Retrieval Service (dense + keyword candidate sets).

**Outbound Dependencies:** Confidence Threshold Evaluator.

**Failure Impact:** Re-ranking is an in-process computation; failure would propagate as an unhandled exception in the query pipeline, resulting in a `500` response for that query. The error is logged.

---

### Confidence Threshold Evaluator (Semantic Kernel)

**Responsibility:** Computes a confidence score from the top-ranked chunk's cosine similarity score. Compares this score against the configured threshold. If below threshold, signals abstention. If above threshold, forwards the ranked context to the Prompt Builder.

**Inbound Dependencies:** Re-ranking Service (ranked chunk list with scores).

**Outbound Dependencies:** Abstention path (returns structured response to Query Controller) or Prompt Builder (on pass).

**Failure Impact:** If the evaluator produces an indeterminate result (e.g., empty result set), it defaults to abstention. It never forwards an empty context to the LLM.

---

### Prompt Builder (Semantic Kernel)

**Responsibility:** Assembles the LLM system prompt and user prompt from the ranked context chunks and the user's question. The system prompt explicitly instructs the model to answer only from the provided context and to use the abstention format if the context is insufficient.

**Inbound Dependencies:** Confidence Threshold Evaluator (approved context chunks with metadata).

**Outbound Dependencies:** OpenAI gpt-4o-mini or gpt-4o (chat completion API).

**Failure Impact:** A malformed prompt (e.g., context exceeds token limit) triggers a truncation fallback: the lowest-ranked chunks are removed until the prompt fits within the model's context window.

---

### Citation Formatter (Semantic Kernel)

**Responsibility:** After LLM response generation, extracts the document name, section, and page number from the metadata of the context chunks that were included in the prompt. Assembles a structured citation array and appends it to the response payload.

**Inbound Dependencies:** Prompt Builder (context chunk metadata), LLM response.

**Outbound Dependencies:** Query Controller (structured response with citations).

**Failure Impact:** If citation metadata is missing from a chunk (data integrity issue at ingestion time), the citation for that chunk is omitted. The overall response is not suppressed, but the missing citation is flagged in the observability log.

---

### Evaluation Service (Background Worker)

**Responsibility:** During the nightly maintenance job, selects a random sample of answered query records from the audit log, reconstructs the query-context-answer triples, and calls the OpenAI API via Semantic Kernel to compute faithfulness, context recall, and answer relevance scores.

**Inbound Dependencies:** PostgreSQL (query audit records), OpenAI gpt-4o-mini (evaluation judge).

**Outbound Dependencies:** PostgreSQL (metric writes), Job Orchestrator (threshold check).

**Failure Impact:** Evaluation failure does not affect the query path. Failed evaluation runs are logged. If evaluation fails for three consecutive nights, a system alert is raised to the Super Admin.

---

### Job Orchestrator (Background Worker)

**Responsibility:** Coordinates the nightly maintenance workflow: document expiry detection, status updates, embedding cleanup, cache invalidation, RAG evaluation trigger, metric threshold comparison, and alert generation.

**Inbound Dependencies:** Hangfire cron schedule, PostgreSQL (document and metric records).

**Outbound Dependencies:** Ingestion Controller (embedding deletion), Redis (cache invalidation), Evaluation Service, Notification Service, PostgreSQL (audit and alert writes).

**Failure Impact:** If the Job Orchestrator fails mid-run, the next scheduled run re-evaluates the same criteria. Partial runs are safe because each step is idempotent: re-checking expiry and re-deleting already-deleted embeddings causes no harm.

---

### Notification Service (ASP.NET Core + Background Worker)

**Responsibility:** Publishes real-time events to connected Next.js clients via SignalR. Events include: ingestion started, ingestion completed, ingestion failed, nightly job completed, and quality alert raised.

**Inbound Dependencies:** Ingestion Controller (job status events), Job Orchestrator (maintenance events), Alert logic.

**Outbound Dependencies:** SignalR Hub (WebSocket push to Next.js clients).

**Failure Impact:** If SignalR is unavailable (e.g., hub unreachable), events are dropped silently. The source-of-truth data (PostgreSQL status) remains correct; admins can refresh the dashboard to see current status. This is acceptable because SignalR is a UX enhancement, not a data integrity mechanism.

---

### Audit Logging Service (ASP.NET Core + Background Worker)

**Responsibility:** Writes immutable audit records to PostgreSQL for all significant events: document upload, ingestion status changes, query submissions, query outcomes (answered/abstained), feedback submissions, document retirements, admin actions, and nightly job results.

**Inbound Dependencies:** All application components (query, ingestion, feedback, admin, maintenance flows).

**Outbound Dependencies:** PostgreSQL (audit table writes).

**Failure Impact:** Audit write failures are logged to the application log and do not block the primary operation (e.g., a failed audit write does not fail the user's query). However, persistent audit write failures trigger a high-priority alert.

---

## 6. Data Flow by Use Case

### Ingestion Data Flow

1. ASP.NET Core API receives the multipart upload request. Auth Middleware validates the JWT and confirms HR Admin or Super Admin role. The scope claim is not required for upload authorization; role alone is sufficient.
2. The API validates metadata, stores the raw file in the file store, and writes a `documents` record to PostgreSQL with `status = Pending`. The response to the client is `202 Accepted` immediately.
3. The API enqueues a Hangfire job with the `documentId`. Hangfire persists the job to its PostgreSQL-backed job store before returning, ensuring durability.
4. The Hangfire worker picks up the job. The Ingestion Controller updates `status = Processing` in PostgreSQL and publishes a `ProcessingStarted` event to SignalR.
5. The Ingestion Controller reads the file from the file store. For PDF, it uses a .NET PDF parsing library; for DOCX, an OpenXML parser. Raw text is extracted with page number preservation.
6. The Semantic Kernel Semantic Chunker splits the raw text into chunks of approximately 400–600 tokens, respecting paragraph and section boundaries. Each chunk records: chunk sequence number, source page range, section header (if detectable), character offset start/end.
7. For each chunk, Semantic Kernel calls OpenAI text-embedding-3-small. The embedding call is retried up to three times with exponential backoff (1s, 2s, 4s). If all retries fail, the job is marked `Failed` for transient-API reasons and Hangfire re-enqueues it up to its configured global retry limit.
8. Successful embeddings are written to the `document_chunks` table in PostgreSQL (pgvector), associating each chunk with its parent `documentId` and including all metadata fields.
9. After all chunks are written, the Ingestion Controller updates `status = Completed` in PostgreSQL.
10. The Notification Service publishes a `IngestionCompleted` event to SignalR. The Next.js admin UI receives it via WebSocket and updates the document row in the dashboard without a page reload.
11. The Audit Logging Service writes a complete ingestion event record to the `audit_events` table.

**Authorization boundary:** Only HR Admin and Super Admin roles can trigger ingestion. The document scope assigned at upload time is stored as metadata on the `documents` record and propagated to every chunk; retrieval queries filter on this scope at the SQL level.

**Retry boundary:** Transient OpenAI API failures (5xx, rate limit 429) are retried within the Hangfire job. Permanent parsing failures (corrupt file, unsupported encoding) set `status = Failed` immediately without retry.

---

### Query Data Flow

1. The Next.js UI sends `POST /api/query` with the question text in the body and the JWT in the Authorization header.
2. Auth Middleware validates the JWT and injects the caller's `userId`, `role`, and `documentScopeIds` claims into the request context. An invalid token returns `401` before reaching the Query Controller.
3. The Query Controller normalizes the question (trim, strip control characters, truncate at 1,000 characters). It hashes the normalized question concatenated with the `documentScopeIds` to form the Redis cache key.
4. Redis is queried with the cache key. On a hit (TTL not expired), the cached response (including citations) is returned directly as an SSE stream chunk followed by the `[DONE]` sentinel. The cache hit is logged in the observability log.
5. On a cache miss, the Retrieval Service embeds the normalized question via OpenAI text-embedding-3-small. The embedding vector and the `documentScopeIds` are passed to pgvector.
6. pgvector executes two queries concurrently:
   - **Dense search:** `SELECT chunk_id, 1 - (embedding <=> query_vector) AS score FROM document_chunks WHERE document_id = ANY(scope_ids) ORDER BY embedding <=> query_vector LIMIT 20`
   - **Keyword search (BM25):** Full-text search over the `chunk_text` column restricted to the same scope, returning top 20 results by BM25 rank.
7. The Re-ranking Service applies RRF to merge both result sets. The final merged list is ranked and the top-K chunks (default K=5) are selected for the prompt window.
8. The Confidence Threshold Evaluator reads the cosine similarity score of the top-ranked chunk. If it is below 0.75 (default threshold), execution halts. The Query Controller returns the structured abstention response directly as a single SSE event. The Audit Logging Service writes `outcome = abstained`.
9. On a confidence pass, the Prompt Builder assembles the system prompt (grounding instruction + abstention fallback instruction), the context block (top-K chunk texts with inline metadata: document name, section, page number), and the user's question.
10. The Query Controller opens an SSE connection to the caller and calls OpenAI gpt-4o-mini (or gpt-4o if escalation is active) via Semantic Kernel with `stream: true`. Each token chunk received from OpenAI is forwarded as an SSE `data` event to the Next.js client.
11. After the LLM response stream completes, the Citation Formatter builds the citations array from the chunk metadata of the chunks included in the prompt. A final SSE event carries the structured citation payload.
12. The Query Controller writes the completed response and citations to Redis with a TTL of 1 hour, keyed by the cache key from step 3.
13. The Observability Logging Service writes the full query telemetry record: userId, question hash, scope hash, cache hit/miss, top chunk scores, model used, latency breakdown (embedding time, retrieval time, generation time), outcome, abstention flag.
14. The Audit Logging Service writes the compliance audit record to PostgreSQL.

**Authorization boundary:** The `documentScopeIds` are extracted exclusively from the JWT claims, not from query parameters. The SQL WHERE clause filters on these IDs at the database level. Post-retrieval filtering is not used; scope is enforced before any data is loaded.

**Caching boundary:** The cache key includes the document scope hash, so a cached response for an Employee is never served to an HR Admin (their scope hashes differ).

**Threshold boundary:** Abstention fires before any LLM API call is made. If the Confidence Threshold Evaluator returns below-threshold, OpenAI is never contacted for that query.

---

### Maintenance Data Flow

1. Hangfire fires the nightly cron job at 01:00 PST. The Job Orchestrator begins execution and writes a `MaintenanceStarted` event to the audit log.
2. The Job Orchestrator queries `documents` in PostgreSQL for records where `effective_end_date < NOW()` or `status = RetirementPending` or (`status = Processing` AND `updated_at < NOW() - INTERVAL '2 hours'`).
3. For each matched document, the status is updated to `Retired` or `Stale` in PostgreSQL.
4. The Ingestion Controller runs an embedding cleanup: `DELETE FROM document_chunks WHERE document_id = ANY(retired_ids)`. pgvector removes the associated vector rows.
5. Redis cache invalidation: for each retired document, the cache key namespace for all scope hashes that included that document is flushed. If per-document cache tagging was implemented, tagged keys are deleted directly.
6. The Evaluation Service queries the `query_audit` table for answered queries (non-abstentions) from the past 24 hours. A random sample of up to 50 queries is selected.
7. For each sampled query, the Evaluation Service reconstructs the query-context-answer triple (from the audit record's stored retrieved chunk IDs and the answer text) and submits it to OpenAI via a Semantic Kernel evaluation prompt that judges faithfulness, context recall, and answer relevance on a 0–1 scale.
8. Computed scores are written to the `rag_evaluation_metrics` table with the run timestamp and sample size.
9. The Job Orchestrator computes rolling 3-night averages for each metric. If faithfulness < 0.85 for 3 consecutive nights, the system sets a `ModelEscalation = gpt-4o` flag in the system configuration table and writes an escalation event to the audit log.
10. If any metric average is below threshold, the Job Orchestrator writes a `QualityAlert` record to the `alerts` table and triggers the Notification Service to dispatch alert notifications to all Super Admins and HR Admins.
11. The Job Orchestrator writes a `MaintenanceCompleted` event to the audit log with a summary of all actions taken.

---

## 7. Data Architecture

### Operational Data (PostgreSQL)

**documents table:** Stores per-document metadata. Fields: `document_id` (UUID PK), `name`, `category`, `file_path`, `file_type` (PDF/DOCX), `scope_role_ids` (array), `department_scope_id`, `effective_start_date`, `effective_end_date`, `status` (Pending/Processing/Completed/Failed/Retired), `uploaded_by` (user ID), `created_at`, `updated_at`, `failure_reason`.

**document_chunks table (pgvector):** Stores parsed text chunks and their vector embeddings. Fields: `chunk_id` (UUID PK), `document_id` (FK), `chunk_sequence`, `chunk_text`, `embedding` (vector(1536)), `page_start`, `page_end`, `section_header`, `char_offset_start`, `char_offset_end`, `created_at`. The `embedding` column uses an HNSW index for approximate nearest-neighbor search.

**query_audit table:** Stores every query event for compliance and evaluation. Fields: `query_id` (UUID PK), `user_id`, `user_role`, `question_hash`, `question_text` (retained for evaluation; purge schedule TBD by policy), `scope_hash`, `outcome` (answered/abstained), `top_chunk_ids` (array of chunk UUIDs used in the prompt), `answer_text`, `citations_json`, `model_used`, `cache_hit` (boolean), `abstention_reason`, `total_latency_ms`, `created_at`.

**feedback table:** Stores user feedback on answered queries. Fields: `feedback_id` (UUID PK), `query_id` (FK), `user_id`, `rating` (thumbs_up/thumbs_down), `comment_text`, `is_flagged_for_review` (boolean), `reviewed_at`, `reviewed_by`, `review_action` (reviewed/dismissed/escalated), `created_at`.

**rag_evaluation_metrics table:** Stores nightly RAG evaluation results. Fields: `run_id` (UUID PK), `run_date`, `sample_size`, `avg_faithfulness`, `avg_context_recall`, `avg_answer_relevance`, `model_used`, `escalation_triggered` (boolean), `created_at`.

**alerts table:** Stores quality degradation and system alerts. Fields: `alert_id` (UUID PK), `alert_type` (faithfulness_breach/context_recall_breach/answer_relevance_breach/evaluation_failure), `metric_name`, `metric_value`, `threshold_value`, `consecutive_breach_count`, `resolved_at`, `created_at`.

**audit_events table:** Immutable event log for all system actions. Fields: `event_id` (UUID PK), `event_type`, `actor_user_id`, `entity_type` (document/query/feedback/alert/system), `entity_id`, `event_details_json`, `created_at`.

**system_config table:** Stores runtime-configurable system parameters. Fields: `config_key` (PK), `config_value`, `updated_by`, `updated_at`. Keys include: `confidence_threshold`, `active_generation_model`, `escalation_active`.

### Cache Data (Redis)

Each Redis key follows the pattern `query:v1:{sha256(normalized_question + scope_hash)}`. The value is a JSON blob containing the full answer text and citations array. TTL is 1 hour by default, configurable per-scope. Keys are evicted on LRU when memory pressure requires it. Cache is considered warm for frequent queries about 13th month pay, maternity leave, overtime computation, and holiday pay — the most common HR inquiry categories.

### Data Store Summary Table

| Data Store | Stores | Write Path | Read Path | Retention / Lifecycle Notes |
|---|---|---|---|---|
| **PostgreSQL — documents** | Document metadata, ingestion status | API on upload; Hangfire worker on status update | API on document list/admin queries | Retained indefinitely; retired documents keep their metadata row with `status = Retired` |
| **PostgreSQL — document_chunks + pgvector** | Chunk text, vector embeddings, chunk metadata | Hangfire ingestion worker | Retrieval Service at query time | Embeddings deleted on document retirement; recreated if document is re-ingested |
| **PostgreSQL — query_audit** | Query events, answers, citations, outcome | ASP.NET Core API at query completion | Evaluation Service (sampling), Admin dashboard | Minimum 90 days; question text purge schedule governed by company data retention policy |
| **PostgreSQL — rag_evaluation_metrics** | Nightly RAG scores, escalation flags | Evaluation Service (nightly job) | Admin observability dashboard | 90-day minimum retention |
| **PostgreSQL — audit_events** | All system events (immutable) | All components via Audit Logging Service | Admin dashboard, compliance review | Retained indefinitely or per regulatory schedule |
| **Redis** | Semantic query response cache | Query Controller on cache miss with answer | Query Controller on cache lookup | 1-hour TTL per key; LRU eviction; volatile data — loss acceptable |

---

## 8. RAG Architecture

### Document Parsing Strategy
Uploaded PDFs are parsed using a .NET PDF extraction library (e.g., PdfPig or iTextSharp) with page number tracking enabled. DOCX files are parsed via OpenXML SDK. Raw extracted text preserves paragraph structure and page boundaries. Section headers (identified by font size heuristics for PDF or heading styles for DOCX) are captured as metadata per-paragraph to support citation assembly.

### Chunking Strategy
The Semantic Chunker applies paragraph-aware chunking targeting 400–600 tokens per chunk (using the tiktoken encoder for gpt-4o-mini compatibility). Chunk boundaries respect paragraph breaks: a chunk is never split mid-sentence. If a paragraph exceeds 600 tokens, it is split at the nearest sentence boundary. A 10% token overlap is applied between consecutive chunks to preserve contextual continuity across boundaries. Each chunk stores: chunk sequence number, source document ID, page start, page end, section header, and character offsets. Page numbers are derived from the parser's page boundary tracking, not from footer text extraction.

### Embedding Strategy
Each chunk is embedded with OpenAI text-embedding-3-small, which produces 1,536-dimensional dense vectors. Embeddings are stored in the `document_chunks` table in the pgvector `vector(1536)` column. An HNSW index (m=16, ef_construction=64) is built on the embedding column per document scope to accelerate approximate nearest-neighbor search. Query embedding uses the same model, ensuring vector space consistency between document embeddings and query embeddings.

### Hybrid Retrieval Design
The Retrieval Service issues two concurrent queries against PostgreSQL for each incoming question:

1. **Dense retrieval:** pgvector cosine similarity search (`<=>` operator) over the `embedding` column, filtered to `document_id IN (scope_ids)`. Returns top 20 candidates with their cosine similarity scores.

2. **Keyword retrieval (BM25):** PostgreSQL full-text search using `tsvector`/`tsquery` over the `chunk_text` column, filtered to the same scope. Returns top 20 candidates with their `ts_rank` scores.

Philippine labor law text contains highly specific terminology (e.g., "RA 11210", "13th month pay", "night differential", "SSS contribution", "DOLE"). BM25 keyword search ensures these exact terms are retrieved even when the semantic embedding may conflate them with broader concepts. Hybrid retrieval combines the precision of keyword matching with the conceptual reach of dense search.

### Re-ranking Approach
The Retrieval Service applies Reciprocal-Rank Fusion (RRF) to merge the dense and keyword result sets. Each chunk's RRF score is `1 / (k + rank_in_dense) + 1 / (k + rank_in_keyword)` where `k = 60` (standard RRF constant). Chunks present in only one result set receive a rank of 21 (one beyond the retrieved limit) in the missing set. The merged list is sorted descending by RRF score. The top-K chunks (default K=5) proceed to the confidence evaluator.

### Confidence Threshold Logic
The confidence score is the cosine similarity score of the top-1 chunk in the RRF-ranked list (the highest-scoring chunk after re-ranking). The default threshold is 0.75. This threshold is stored in the `system_config` table and is configurable by the Super Admin without code deployment. The rationale for 0.75 is that Philippine labor law queries typically retrieve highly relevant policy chunks (scores > 0.80) when the question matches an ingested document; a score of 0.75 or below reliably indicates that no specific applicable policy was found.

### Abstention Decision Path
If the top-1 chunk score is below the configured threshold, or if the retrieval result set is empty, the system executes the abstention path:

1. The Confidence Threshold Evaluator returns an `Abstain` signal to the Query Controller.
2. The Query Controller does not call OpenAI. No LLM API cost is incurred.
3. The Query Controller returns: `{ "answer": null, "abstained": true, "reason": "No applicable policy found for this question within your document scope.", "suggestedAction": "Please contact your HR department directly." }`
4. The Next.js UI renders this response in a visually distinct "no policy found" card — not as a regular answer card.
5. The Audit Logging Service writes `outcome = abstained` to the `query_audit` table.

The abstention path is never bypassed. There is no fallback to LLM parametric knowledge.

### Citation Generation Method
Every chunk included in the prompt context carries its metadata fields: `document_name`, `section_header`, `page_start`, and `page_end`. The Citation Formatter collects these metadata fields from all chunks included in the prompt window (the top-K chunks that passed the confidence threshold). It assembles a structured citations array:

```json
{
  "citations": [
    {
      "documentName": "DOLE Labor Code of the Philippines",
      "section": "Article 95 — Right to Service Incentive Leave",
      "pageNumber": 42
    }
  ]
}
```

Citations are returned as a structured JSON payload appended to the SSE response. The Next.js UI renders them as a clickable reference list beneath the answer. Citations are required output metadata; they are not optional formatting. The Citation Formatter must produce at least one citation for every non-abstained answer. If citation metadata is missing due to an ingestion data integrity issue, the answer is still returned but a `citations_incomplete` flag is set in the observability log and the admin dashboard.

### Grounding Policy
The LLM system prompt includes this explicit instruction verbatim:

> "You are a policy assistant. Answer the user's question using ONLY the document excerpts provided below. Do not use any knowledge from your training data or any source not included in the provided excerpts. If the provided excerpts do not contain enough information to answer the question, respond with the exact text: ABSTAIN."

If the model returns the `ABSTAIN` token despite passing the confidence threshold (edge case where the context is retrieved but insufficient), the Citation Formatter detects this and the response is converted to the standard abstention response format. This provides a second-layer abstention guard beyond the score-based threshold.

### Model Escalation Policy
The active generation model is stored in `system_config` as `active_generation_model`. The default value is `gpt-4o-mini`. The escalation trigger is evaluated by the Job Orchestrator during each nightly maintenance run. If the rolling 3-night average faithfulness score is below 0.85, the Job Orchestrator sets `active_generation_model = gpt-4o` and sets `escalation_active = true`. All subsequent Query Controller calls use `gpt-4o` until the nightly run determines that the 3-night average faithfulness has recovered above 0.85, at which point the model is reverted to `gpt-4o-mini` and `escalation_active = false`. The escalation and reversion events are written to the `audit_events` table.

### Evaluation Loop
The Evaluation Service runs nightly as part of the maintenance job. It selects up to 50 answered query records from the past 24 hours. For each sampled record, it reconstructs the evaluation triple: the original question, the retrieved chunk texts (retrieved from `document_chunks` by the stored chunk IDs in `query_audit.top_chunk_ids`), and the generated answer text. It submits each triple to OpenAI via a Semantic Kernel evaluation function using the LLM-as-judge pattern with a structured scoring prompt. Scores are averaged across the sample and written to `rag_evaluation_metrics`. These scores drive the escalation policy and dashboard monitoring.

---

## 9. Security Architecture

### Authentication Approach
All API endpoints except `/health` require a valid JWT in the `Authorization: Bearer` header. The ASP.NET Core JWT middleware validates: token signature (against the JWKS endpoint of the configured identity provider), token expiry (`exp` claim), issuer (`iss` claim matching the configured identity provider URL), and audience (`aud` claim matching the API identifier). JWKS keys are fetched on startup and refreshed every 24 hours (with a fallback to cached keys for up to 1 hour if the JWKS endpoint is unreachable).

### Authorization and RBAC Enforcement Points
RBAC is enforced at two distinct levels:

1. **Endpoint-level authorization:** ASP.NET Core policy-based authorization checks the `role` claim from the JWT against the endpoint's required role. Upload endpoints require `HRAdmin` or `SuperAdmin`. Admin dashboard endpoints require `HRAdmin` or `SuperAdmin`. Query endpoints allow all authenticated roles.

2. **Data-level scope enforcement:** The `documentScopeIds` claim from the JWT is injected into the pgvector retrieval query as a SQL `WHERE document_id = ANY(scope_ids)` filter. This runs inside the database. The API layer never loads document chunks and then filters them; the scope is enforced before any data is returned from the database.

### Tenant / Document Scoping Strategy
Document scope is assigned at upload time by the HR Admin as a combination of role access level (Employee, Department Head, HR Admin, or All) and optional department tag. The scope is stored in `documents.scope_role_ids` and propagated to all associated chunks. The JWT `documentScopeIds` claim contains the list of document IDs the caller is authorized to access, derived by the identity provider at token issuance based on the caller's role and department assignment. This claim is not modifiable by the user.

### API Protection
- Rate limiting is applied at the API gateway level: employees are limited to 60 query requests per minute; admins are limited to 120 requests per minute.
- The upload endpoint enforces a maximum file size of 50 MB.
- All inputs (query text, metadata fields) are validated and sanitized at the ASP.NET Core model validation layer before reaching the application logic.
- CORS is configured to allow only the registered Next.js application origin.

### Secret Handling
The OpenAI API key, PostgreSQL connection string, Redis connection string, and JWT signing key configuration are never hardcoded. They are injected at runtime via environment variables. In production, they are managed via a secrets store (e.g., Docker Secrets or a cloud provider secret manager). The CI/CD pipeline reads secrets from GitHub Actions Secrets and injects them into container environment at deployment time.

### Auditability
Every state-changing action — document upload, ingestion outcome, document retirement, query submission, feedback submission, admin review action, model escalation, nightly maintenance run — is written to the `audit_events` table with actor identity, timestamp, entity reference, and a JSON detail blob. Audit records are append-only; there is no update or delete path for audit rows.

### Least-Privilege Principles
- The PostgreSQL user for the API process has SELECT, INSERT, UPDATE permissions on operational tables and SELECT, INSERT, DELETE on `document_chunks`. It has no DDL permissions.
- The PostgreSQL user for the Hangfire background worker has SELECT, INSERT, UPDATE, DELETE on the Hangfire schema and the same permissions as the API user on operational tables.
- The OpenAI API key is scoped to the specific models required (text-embedding-3-small, gpt-4o-mini, gpt-4o) if the OpenAI API supports key-level model restrictions.
- The Next.js application has no direct database access; all data access goes through the ASP.NET Core API.

### Abuse Prevention and Misuse Handling
- Repeated abstention-triggering queries from the same user in a short time window are logged without rate-limiting enforcement in Phase 1 (rate limiting applies to volume, not content).
- The audit log allows the Super Admin to identify users who are submitting large query volumes or submitting queries that repeatedly trigger abstention (potential gap in policy coverage, not necessarily abuse).
- The LLM grounding policy prevents prompt injection from affecting answer content, since the LLM is instructed to answer only from the provided context.

---

## 10. Resilience and Failure Handling

### Background Retry Strategy
Hangfire jobs use a configured retry policy with exponential backoff: 3 retries at 1-minute, 5-minute, and 15-minute intervals. Transient failures (OpenAI 429 rate limit, OpenAI 5xx, network timeout) are automatically retried. Permanent failures (file parsing errors, document not found in file store) are not retried; the job is marked `Failed` immediately.

### Transient Failure Handling
The Retrieval Service wraps OpenAI embedding calls in a Polly retry policy: up to 3 attempts with exponential backoff (1s, 2s, 4s jitter). If all retries fail, the query returns a `503 Service Temporarily Unavailable` with a user-facing message: "The assistant is temporarily unavailable. Please try again in a moment." The error is logged with the full exception.

### Idempotency Expectations
Hangfire ingestion jobs are idempotent by design. If a job is re-enqueued (due to worker restart or Hangfire retry), the Ingestion Controller checks the current `document_status` in PostgreSQL at job start. If the status is already `Completed`, the job exits immediately without re-processing. If the status is `Failed`, the job re-processes from the beginning. Existing `document_chunks` for the document are deleted before re-ingestion begins to avoid duplicate embeddings.

### Degraded-Mode Behavior
- **Redis unavailable:** The Query Controller catches the Redis connection exception and proceeds directly to retrieval. Cache reads and writes are skipped. Query latency increases but functionality is unaffected. The Redis failure is logged as a warning.
- **SignalR unavailable:** The Notification Service catches the hub connection exception and silently drops the notification. The admin dashboard requires a manual refresh to see current status. The underlying data in PostgreSQL is unaffected.
- **Nightly maintenance job failure:** The query path is unaffected. The failed job is logged in the Hangfire dashboard and in the `audit_events` table. The next scheduled nightly run re-evaluates all maintenance criteria.

### Cache Failure Behavior
Redis cache failures are non-fatal. The system treats any Redis exception as a cache miss and proceeds to live retrieval. No circuit breaker is required for Redis in Phase 1 given the low-criticality nature of the cache.

### Model / Provider Failure Behavior
- **OpenAI embedding failure (query path):** After 3 retries, return `503` to the caller. Do not return a cached response from a different scope.
- **OpenAI generation failure (query path):** After 3 retries, return `503` to the caller. The SSE stream is closed with a `[ERROR]` event so the Next.js UI can display an error state.
- **OpenAI generation failure (evaluation path, nightly):** Evaluation for the affected sample query is skipped. The overall nightly run continues. If more than 50% of the sample fails evaluation, the nightly run writes a `EvaluationFailed` alert.

### Partial Ingestion Recovery
If a Hangfire ingestion job fails after some chunks have been written to pgvector, the job is re-enqueued (per the retry policy). When the job restarts, the Ingestion Controller deletes all existing `document_chunks` for the `documentId` before re-parsing and re-embedding. This ensures the chunk set is always complete and consistent; partial embedding states never persist to query availability.

### Alerting Triggers
Alerts are generated in the following conditions:
- Any RAG quality metric average falls below its configured threshold during a nightly run.
- Faithfulness falls below 0.85 for 3 consecutive nights (model escalation alert).
- A document ingestion job fails after all Hangfire retries are exhausted.
- The nightly maintenance job fails to complete (detected on the following night's run by comparing `run_date` in `rag_evaluation_metrics`).
- Audit write failures occur more than 3 times in a 5-minute window (signals data integrity risk).

---

## 11. Observability and Quality Architecture

### Logs
All application components emit structured JSON logs to stdout. Log fields include: `timestamp`, `level`, `component` (e.g., `QueryController`, `IngestionController`), `traceId`, `userId` (where applicable), `documentId` (where applicable), `durationMs`, `outcome`, and `errorDetails`. Logs are collected by the Docker container runtime and can be forwarded to any log aggregation system (ELK, Loki, Azure Monitor) in a future phase. In Phase 1, logs are readable via Docker log output.

### Metrics
The following application-level metrics are written to PostgreSQL and exposed via the admin dashboard:

- **Query metrics:** Total queries per hour, cache hit rate, abstention rate, p50/p95 query latency, model usage (gpt-4o-mini vs. gpt-4o), error rate.
- **Ingestion metrics:** Documents ingested per day, average ingestion duration, failure rate, retry count distribution.
- **Maintenance metrics:** Documents retired per run, cache keys invalidated, evaluation sample size, evaluation completion rate.

### Traces
In Phase 1, distributed tracing is not implemented. A `traceId` is generated per request (query or ingestion job) and included in all log lines for that request, enabling manual log correlation across components.

### Business Telemetry
- **Abstention rate by topic category:** The dashboard shows the percentage of queries that resulted in abstention, grouped by detected topic keywords. High abstention rates on specific topics signal policy gaps for HR Admin review.
- **Most queried topics:** Top-10 query terms by frequency, derived from question hash grouping in the query audit table.
- **Flagged query count:** Number of queries flagged by user feedback (thumbs-down) pending admin review.
- **Document coverage:** Per-document query hit count (how often each document's chunks appeared in answered queries) helps HR Admins identify underused or missing documents.

### RAG Evaluation Telemetry
The nightly evaluation run writes the following to `rag_evaluation_metrics`:
- `avg_faithfulness`: Does the generated answer's claims appear in the retrieved context?
- `avg_context_recall`: Were the relevant policy chunks retrieved for the sample questions?
- `avg_answer_relevance`: Does the answer address the question asked?
- `sample_size`: Number of queries evaluated.
- `model_used`: The generation model used during the evaluation period.
- `escalation_triggered`: Whether this run triggered a model escalation.

### Faithfulness Monitoring
Faithfulness is monitored as the primary quality gate because a faithfulness score below 0.85 indicates the LLM is generating claims not supported by the retrieved context — the highest-risk failure mode in a regulatory policy assistant. The 3-night rolling average is used (instead of a single night) to avoid reacting to a single anomalous sample.

### Context Recall Monitoring
Context recall measures retrieval quality: whether the right policy chunks were retrieved. Low context recall indicates that the hybrid retrieval or chunking strategy needs tuning (e.g., chunk size too large, HNSW index parameters suboptimal, or the relevant document has not been ingested).

### Answer Relevance Monitoring
Answer relevance measures whether the generated answer addresses the user's question. Low answer relevance (while faithfulness is high) indicates prompt engineering issues or that the retrieved context, while accurate, did not contain the right information to construct a relevant answer.

### Threshold Breach Alerts
- Faithfulness < 0.85 for 3 consecutive nights → model escalation + admin alert.
- Context recall < 0.75 for any single night → admin alert (no escalation; tuning action required).
- Answer relevance < 0.75 for any single night → admin alert.
- All three metrics nominal → no alert generated.

### Production Diagnostics for Admins
The admin dashboard exposes:
- Per-document ingestion status with failure reasons.
- Per-query audit view: question, answer, citations, chunks retrieved, confidence score, model used, latency — accessible to HR Admin and Super Admin only.
- RAG metric trend chart for the past 30 days.
- Active alert list with metric values and thresholds.
- Flagged query review queue with original question, answer, and user feedback comment.
- System configuration view (active model, confidence threshold, escalation status) — editable by Super Admin only.

---

## 12. Deployment Architecture

### Runtime Environments
Three environments are defined: **Development** (local Docker Compose, developer machines), **Staging** (single-server Docker deployment, used for pre-production validation), and **Production** (single-server or multi-server Docker deployment, serving real users).

### Docker Packaging Boundaries
Four Docker images are produced:

1. **`laborpolicy-ui`** — Next.js application image. Built with `next build` and served via the Next.js production server. Stateless; no volume mounts required.
2. **`laborpolicy-api`** — ASP.NET Core API image. Contains the REST API, JWT middleware, SignalR hub, Query Controller, and all Semantic Kernel pipeline components. Stateless; connects to PostgreSQL and Redis via environment-variable connection strings.
3. **`laborpolicy-worker`** — ASP.NET Core Hangfire background worker image. Shares the same application code as the API image but runs with the Hangfire server activated and the web API deactivated. Connects to the same PostgreSQL (Hangfire job store) and Redis.
4. **`laborpolicy-db`** — PostgreSQL 16 with pgvector extension pre-installed. Initialized with the Entity Framework Core migration scripts on first start. Mounts a named volume for data persistence.

Redis uses the official `redis:7-alpine` image without customization.

### CI/CD Flow (GitHub Actions)
The pipeline defines three workflows:

1. **`ci.yml` (on every pull request):** Runs .NET unit tests, Next.js lint and type checks, and Docker build validation for all images. Must pass before merge.

2. **`build-and-push.yml` (on merge to `main`):** Builds all four Docker images, tags them with the Git SHA, and pushes to the container registry (GitHub Container Registry or a private registry).

3. **`deploy.yml` (on merge to `release` or manual trigger for production):** Pulls the latest tagged images, applies Entity Framework Core database migrations using a one-shot migration container, and restarts the running containers on the target host via SSH. Rollback is achieved by re-deploying the previous image tag.

### Promotion Path
Developers merge to `main` → images are built and pushed → auto-deployed to Staging → manual approval gate in GitHub Actions → deployed to Production.

### Configuration Strategy
All environment-specific configuration is externalized:
- `ASPNETCORE_ENVIRONMENT` (Development/Staging/Production)
- `DATABASE_CONNECTION_STRING`
- `REDIS_CONNECTION_STRING`
- `OPENAI_API_KEY`
- `JWT_AUTHORITY` (identity provider JWKS URL)
- `JWT_AUDIENCE`
- `CONFIDENCE_THRESHOLD` (overridable at startup; persisted to system_config on first run)
- `HANGFIRE_POLLING_INTERVAL_SECONDS`
- `SIGNALR_BACKPLANE_REDIS_CONNECTION` (required only if API scales horizontally)

Secrets are managed via GitHub Actions Secrets (CI/CD) and injected into Docker containers at runtime via environment variables. No secrets appear in Docker images, source code, or configuration files committed to the repository.

### Scaling Considerations
- **Phase 1 (single server):** All containers run on a single host with Docker Compose. This is sufficient for SME/BPO deployments with fewer than 200 concurrent users.
- **Phase 2 (horizontal API scaling):** If query load exceeds single-server capacity, the `laborpolicy-api` and `laborpolicy-ui` containers scale horizontally behind a load balancer. SignalR requires a Redis backplane for cross-instance event delivery. The `laborpolicy-worker` scales horizontally by running additional Hangfire worker instances (Hangfire's PostgreSQL-backed queue is safe for concurrent workers).

### Networking Assumptions
- The system is deployed on a private network. The Next.js UI is the only container exposed externally (via port 443 with TLS termination at a reverse proxy).
- The ASP.NET Core API, Hangfire worker, PostgreSQL, and Redis containers are on an internal Docker network with no external port exposure.
- All external API calls (OpenAI) originate from the Hangfire worker and ASP.NET Core API containers via outbound HTTPS. No inbound connections from OpenAI are required.

---

## 13. Key Decisions and Tradeoffs

| Decision | Why Chosen | Benefit | Tradeoff / Risk |
|---|---|---|---|
| **Hybrid retrieval (dense + BM25) over dense-only** | Philippine labor law contains exact statutory terms (RA numbers, article references, DOLE-specific terminology) that semantic embeddings may conflate or miss. BM25 captures exact-term matches that dense search alone would score lower. | Higher recall for regulatory terminology; reduces abstention on questions about specific laws or articles. | Two concurrent database queries per user request (slightly higher PostgreSQL load); RRF merge adds marginal computation time. |
| **Async ingestion via Hangfire over synchronous** | Document embedding via OpenAI API is slow (seconds to minutes for large documents) and subject to transient API failures. Blocking the upload request for this duration creates poor UX and risks timeout. | API returns 202 in under 2 seconds; admin UI is unblocked immediately; Hangfire provides durable retry without user involvement. | Ingestion completion is not guaranteed by the time the upload response is received; admin must monitor status dashboard. |
| **Abstention over always-answer** | In a legal and HR policy context, a hallucinated answer is worse than no answer. An employee acting on incorrect leave entitlement information creates HR and legal risk. | Eliminates hallucinated policy answers; builds user trust in the system as a reliable source. | Higher abstention rate on edge-case questions may frustrate users who expect the system to attempt an answer; requires ongoing document coverage monitoring. |
| **Semantic caching in Redis over no caching** | SME and BPO environments produce highly repetitive queries (the same 10–15 questions about 13th month, overtime, maternity leave appear daily). Caching these responses eliminates redundant OpenAI API calls. | Reduces OpenAI cost by caching the most common queries; reduces query latency for repeat questions; reduces PostgreSQL retrieval load. | Cache must be invalidated when source documents are updated or retired; stale cache entries could return outdated policy information if invalidation is missed. |
| **Background jobs for maintenance over inline processing** | Nightly evaluation requires sampling 50 queries and calling OpenAI for each — this cannot run during a user-facing request. Document expiry and embedding cleanup are bulk operations that may touch hundreds of records. | Isolates expensive batch operations from the user-facing query path; nightly run failures do not degrade query availability. | Maintenance failures are detected only on the next scheduled run; a bug in the maintenance job could go unnoticed for 24 hours without alerting. |
| **Streaming SSE responses over non-streaming** | gpt-4o-mini can take 5–10 seconds to generate a complete answer to a complex labor law question. Non-streaming would require the user to wait with no feedback. | Users see the first tokens within ~3 seconds, providing a responsive feel; reduces perceived latency significantly. | SSE requires the API to maintain an open connection per active query; adds connection management complexity in the API and load balancer configuration. |
| **pgvector (self-hosted) over managed vector database** | A dedicated managed vector database (Pinecone, Weaviate cloud) adds subscription cost and an external network dependency. pgvector integrates directly with the existing PostgreSQL instance, sharing the same operational and backup tooling. | No additional vendor cost; single database to operate and back up; SQL scope filtering is trivially applied via WHERE clause. | pgvector HNSW index performance degrades beyond ~1M vectors without tuning; for Phase 1 (< 500 documents, < 1M chunks), this is not a concern. Requires PostgreSQL operational expertise. |

---

## 14. Risks and Mitigations

| Risk | Likely Cause | Impact | Mitigation |
|---|---|---|---|
| **LLM generates policy answer contradicting the source document** | Prompt injection via user query, or model confusion when multiple conflicting policy chunks are retrieved | Employee acts on incorrect leave or benefits information; legal and HR liability | Strict grounding policy in system prompt; second-layer abstention on ABSTAIN token detection; mandatory faithfulness evaluation; citation display allows HR to verify source |
| **OpenAI API outage blocks all queries** | OpenAI infrastructure failure or rate limit exhaustion | All user queries fail; employees unable to self-serve | Retry-with-backoff policy; graceful 503 response with user-facing message; consider gpt-4o or Azure OpenAI as a failover endpoint in a future phase |
| **Outdated document returns stale policy answer** | HR Admin forgets to retire a superseded policy; nightly expiry detection based on `effective_end_date` only works if the date was set correctly at upload | User receives answer based on a policy that has been updated or revoked | Mandatory `effective_end_date` field at upload time; nightly maintenance checks for expired dates; user feedback flagging surfaces stale-answer candidates to HR Admin |
| **pgvector embedding index degradation** | Large number of documents ingested without HNSW index maintenance; PostgreSQL VACUUM not running | Increased retrieval latency; lower recall in dense search | Schedule regular PostgreSQL VACUUM and ANALYZE on `document_chunks`; monitor query latency via observability metrics; reindex HNSW after bulk ingestion events |
| **Redis cache serves stale response after document retirement** | Cache invalidation misses a scope hash associated with the retired document | User receives a cached answer citing a retired document | Cache keys are tagged with scope hashes; retirement triggers targeted cache key purge; 1-hour TTL limits staleness window; nightly maintenance performs a full scope cache flush for retired documents |
| **High abstention rate due to missing document coverage** | Philippine labor law is broad; company handbook may not cover all employee questions | Employees cannot self-serve common questions; HR Admin query volume does not decrease | Abstention rate dashboard metric surfaced to HR Admin; repeated abstentions on the same topic appear in flagged queries dashboard as coverage gap candidates |
| **Confidential HR documents leaked to lower-privilege roles** | Bug in JWT claim extraction or scope filtering logic | Breach of employee privacy; legal exposure under Philippine Data Privacy Act | Dual enforcement (JWT middleware role check + SQL scope filter); integration test for every role-scope combination; audit log captures all queries with scope metadata |
| **Hangfire job table growth degrades PostgreSQL performance** | Completed and failed job records accumulate without cleanup | Slower Hangfire dashboard and job queue queries | Configure Hangfire's built-in automatic expiration: completed jobs retained 24 hours, failed jobs retained 7 days, then automatically deleted |
| **Mixed-language queries (Filipino/English) reduce retrieval accuracy** | Embedding model may not fully align Filipino-language query embeddings with English-language document embeddings | Higher abstention rate for Filipino-language questions; employees who prefer Tagalog are underserved | Include Filipino-language synonyms for key policy terms in chunk metadata (tag augmentation at ingestion); evaluate retrieval quality on a Filipino-language test set after initial deployment |
| **nightly RAG evaluation metrics based on small sample are noisy** | Sample of 50 queries per night is insufficient to detect gradual quality degradation reliably | Model escalation triggered by a single bad night; or quality degradation missed because bad queries were not sampled | Use a 3-night rolling average (not single-night) as the escalation trigger; increase sample size if query volume grows; retain evaluation triples for manual review by Super Admin |

---

## 15. Architecture Assumptions

- **AS-01:** A single PostgreSQL instance (with pgvector) handles both operational relational data and vector embedding storage. Given the expected document volume (< 500 documents, estimated < 250,000 chunks at 500 tokens/chunk average), pgvector HNSW index performance is adequate without a dedicated vector database.

- **AS-02:** The identity provider is external and already exists. The system's JWT middleware is configured with the provider's JWKS URL and issuer. JWT claims include `userId`, `role`, and `documentScopeIds`. If the identity provider does not natively include `documentScopeIds` in the token, a custom claims enricher or token enhancement middleware must be implemented before Phase 1 completes.

- **AS-03:** OpenAI text-embedding-3-small produces embeddings of 1,536 dimensions. The pgvector column is defined as `vector(1536)`. If the embedding model is changed, all existing embeddings must be dropped and re-generated from stored raw text. Stored raw text (`chunk_text` in `document_chunks`) is retained for this purpose.

- **AS-04:** The Hangfire job store uses the same PostgreSQL instance as the application. In Phase 1 this is acceptable. If job throughput increases significantly (e.g., mass document re-ingestion), a separate PostgreSQL schema or database should be allocated to Hangfire to isolate job store I/O from application data I/O.

- **AS-05:** BM25 keyword search is implemented using PostgreSQL built-in full-text search (`tsvector`/`tsquery`). A `tsvector`-typed generated column is added to `document_chunks` for index performance. True BM25 scoring (as opposed to PostgreSQL's `ts_rank`) requires a PostgreSQL extension (e.g., `pg_bm25`/ParadeDB). If true BM25 is unavailable, `ts_rank` provides a reasonable approximation sufficient for Phase 1.

- **AS-06:** The system is assumed to serve fewer than 200 concurrent users at peak, consistent with SME and BPO deployment profiles. PostgreSQL connection pool (via Npgsql) is configured with a maximum of 50 connections. If concurrent user count grows significantly, PgBouncer connection pooling should be introduced.

- **AS-07:** Document files (PDF, DOCX) are stored in a local file system volume mounted to the Docker container. The file path is stored in `documents.file_path`. A migration to object storage (Azure Blob, AWS S3) is architecturally straightforward and can be completed in a future phase without changing the ingestion pipeline beyond the file retrieval step.

- **AS-08:** The HNSW index parameters (m=16, ef_construction=64, ef_search=40) are chosen as baseline values. These will require tuning based on actual query recall measurements after initial deployment. The index can be dropped and rebuilt with new parameters without data loss (chunk text and metadata are preserved in the row).

- **AS-09:** All Philippine labor law source documents are available as digital PDF files. If any source is only available as a scanned image PDF, an OCR step (not included in Phase 1) would be required before text extraction.

- **AS-10:** The nightly maintenance window of 01:00 PST is assumed to be a period of low query activity. If this assumption does not hold (e.g., overnight BPO shifts generate significant query volume), the maintenance job's document deletion and cache flush steps could cause transient retrieval inconsistencies. In this case, the maintenance window should be moved or the deletion steps should be staged.
