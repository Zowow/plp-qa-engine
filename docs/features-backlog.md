# Features Backlog

## 1. Backlog overview
This backlog maps the epics, user stories, business rules, and constraints from the Philippine Labor Policy Q&A Engine artifacts into a structured list of implementable features.
- **Now**: Core value, foundational capabilities that must be built first (e.g. Auth, Ingestion, Query).
- **Next**: Follow-ups that build on core capabilities (e.g. Observability, Maintenance).
- **Later**: Optimizations, advanced features, nice-to-haves.

## 2. Feature list

### F-001 – Authentication & RBAC

**Priority:** Now  
**Ready to Slice:** No  
**Roles:** Employee, Department Head, HR Admin, Super Admin  

**Description:**  
Provide secure access to the API using JWTs issued by an external identity provider. Enforce role-based access control (RBAC) across all endpoints and apply document scope restrictions to ensure users can only retrieve policy documents they are authorized to view.

**Linked Epics / User Stories:**  
- Epic 3: Authentication and Authorization
- US-08: Authenticate via JWT
- US-09: Enforce Document Scope at Retrieval

**Key Constraints:**  
- All API endpoints (except health) require a valid JWT.
- Tokens with expired signatures or insufficient roles must be rejected (401/403).
- Document scope filter must be applied at the pgvector retrieval query level.

**Technical Notes (from system-architecture):**  
- Authentication is handled by an external identity provider.
- RBAC validation happens in ASP.NET Core Middleware.
- Scope IDs are derived from JWT claims and passed into the database query.

**First Slice Suggestions:**  
- Slice 1: "JWT Authentication Middleware + Basic RBAC routing."
- Slice 2: "Document Scope Enforcement in pgvector queries."

---

### F-002 – Document Management & Asynchronous Ingestion Pipeline

**Priority:** Now  
**Ready to Slice:** Yes  
**Roles:** HR Admin, Super Admin  

**Description:**  
Allow administrators to upload PDF and DOCX policy documents. The system asynchronously processes these files, parses the text, generates semantic chunks, retrieves embeddings from OpenAI, and stores them in PostgreSQL (pgvector). The UI is updated in real-time with the ingestion status.

**Linked Epics / User Stories:**  
- Epic 1: Document Management
- US-01: Upload a Company Policy Document
- US-02: View Document Ingestion Status
- US-03: Retire a Document
- Flow 1: Document Ingestion

**Key Constraints:**  
- API must return 202 Accepted within 2 seconds of upload.
- Ingestion status pushed via SignalR.
- Retiring a document must remove pgvector embeddings and invalidate Redis cache.

**Technical Notes (from system-architecture):**  
- Uses Hangfire for durable background job processing.
- Uses Semantic Kernel for paragraph-aware chunking and OpenAI text-embedding-3-small.
- Includes retry-with-backoff for transient OpenAI failures.

**First Slice Suggestions:**  
- Slice 1: "API Upload Endpoint + Hangfire Job Enqueue."
- Slice 2: "Background Worker PDF/DOCX Parsing + Chunking."

---

### F-003 – AI Query & Streaming Interface

**Priority:** Now  
**Ready to Slice:** Yes  
**Roles:** Employee, Department Head, HR Admin, Super Admin  

**Description:**  
A natural-language query interface where users can ask labor law or company policy questions. Answers are streamed back in real-time, backed by a semantic cache, hybrid retrieval, and strict RAG grounding, including structured citations and abstention when no policy is found.

**Linked Epics / User Stories:**  
- Epic 2: AI Query Interface
- US-04: Query the AI Assistant
- US-05: Receive Streamed Answers
- US-06: Receive an Abstention Response
- US-07: Provide Feedback on an Answer
- Flow 2: Query (User-Triggered, Real-Time)

**Key Constraints:**  
- Must abstain and return a specific response structure if retrieval confidence is below 0.75.
- LLM prompt must strictly instruct the model to answer only from provided context.
- Stream responses using Server-Sent Events (SSE).
- Every generated answer must include document citations.

**Technical Notes (from system-architecture):**  
- Redis used for semantic caching (skip LLM on cache hit).
- Hybrid retrieval (pgvector cosine similarity + BM25 keyword) merged via Reciprocal-Rank Fusion (RRF).
- Default generation model: gpt-4o-mini.

**First Slice Suggestions:**  
- Slice 1: "Hybrid Retrieval + Confidence Thresholding."
- Slice 2: "Prompt Construction + SSE Streaming Response."

---

### F-004 – Observability Dashboard & RAG Quality Metrics

**Priority:** Next  
**Ready to Slice:** Yes  
**Roles:** HR Admin, Super Admin  

**Description:**  
Provide a dashboard for admins to monitor ingestion status, view flagged queries with negative feedback, and analyze nightly RAG evaluation metrics (faithfulness, context recall, answer relevance) to track system quality.

**Linked Epics / User Stories:**  
- Epic 4: Observability and RAG Quality
- US-10: Monitor Ingestion Status via Dashboard
- US-11: View RAG Quality Metrics
- US-12: Receive Quality Degradation Alerts

**Key Constraints:**  
- HR Admins only see their uploaded documents; Super Admins see all.
- Escalate to gpt-4o automatically if faithfulness falls below 0.85 for three consecutive nights.
- Generate alerts and notifications for threshold breaches.

**Technical Notes (from system-architecture):**  
- Evaluation relies on an LLM-as-judge prompt.
- Alerts and metric histories are stored in PostgreSQL.

**First Slice Suggestions:**  
- Slice 1: "Admin Dashboard UI + Ingestion Monitoring."
- Slice 2: "RAG Evaluation Metric Viewer + Flagged Queries."

---

### F-005 – Nightly Maintenance & Automation

**Priority:** Next  
**Ready to Slice:** Yes  
**Roles:** System  

**Description:**  
An automated background job that runs nightly to handle document lifecycle management, cache invalidation, and RAG evaluation. It retires expired documents, cleans up stale embeddings, and triggers system alerts based on metric evaluations.

**Linked Epics / User Stories:**  
- Flow 3: Nightly Maintenance

**Key Constraints:**  
- Must run daily at 01:00 PST.
- Must produce detailed audit logs for every action taken.
- Safely handles partial failures by remaining idempotent.

**Technical Notes (from system-architecture):**  
- Orchestrated via Hangfire cron jobs.
- Evaluates up to 50 random answered queries using OpenAI via Semantic Kernel.

**First Slice Suggestions:**  
- Slice 1: "Document Expiry & Embedding Cleanup Job."
- Slice 2: "Nightly RAG Evaluation Sampling & Metric Calculation."

---

## 3. Assumptions and open questions

### Assumptions
- A single-tenant deployment architecture is sufficient for Phase 1.
- Initial document ingestion will be performed manually by Admins.
- Redis cache misses simply fall back to retrieval without breaking the query flow.
- A single threshold (0.75) for confidence checks applies globally across all queries.

### Open Questions (To clarify before slicing)
- **OQ-01 (Auth):** What is the exact schema and JWKS endpoint for the external identity provider?
- **OQ-02 (Scope):** Should Department Head scope filter policies by specific departments, or grant access to all company-wide policies?
- **OQ-03 (Language):** Will the system answer mixed-language (English/Tagalog) queries in the language queried, or enforce English responses?

## 4. Recommended next steps
- **Features to clarify:** Clarify F-001 (Auth) using `project-domain-model` to finalize JWT claim structures and the Identity Provider mechanism.
- **Features to slice first:** F-002 (Document Management & Asynchronous Ingestion Pipeline) or F-003 (AI Query & Streaming Interface) using `project-to-prd-slice`.
- **Sequencing:** Since queries cannot function without documents, establishing the Ingestion Pipeline (F-002) and core Auth (F-001) should precede the Query Interface (F-003). Nightly Maintenance (F-005) and Observability (F-004) can follow.
