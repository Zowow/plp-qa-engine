# artifacts.md — Philippine Labor Policy Q&A Engine

---

## 1. Roles and Access Model

| Role | Can Query the AI Assistant | Can Upload/Manage Documents | Document Scope | Can Access Admin/Observability Dashboard | Notes / Restrictions |
|---|---|---|---|---|---|
| **Super Admin** | Yes | Yes | All documents across all tenants and departments | Yes | Full platform governance. Can manage roles, audit all activity, configure system thresholds, and view all RAG evaluation metrics. Cannot be impersonated by any other role. |
| **HR Admin** | Yes | Yes | Company policy documents and all Philippine labor law sources loaded into the system | Yes (limited: ingestion status, query logs, RAG quality for their scope) | Can upload, activate, deactivate, and retire documents. Can view per-document ingestion status. Cannot modify system-level configuration or global RAG thresholds. |
| **Department Head** | Yes | No | Company-wide policy documents scoped to their department plus all Philippine labor law sources | No | Read-only access. Cannot upload or delete documents. Cannot view other departments' query logs. Query results are filtered to documents within their authorized scope. |
| **Employee** | Yes | No | Company-wide policy documents marked as employee-accessible plus all Philippine labor law sources | No | Read-only access. Cannot view ingestion logs, audit trails, or other users' query history. Query scope is enforced at retrieval time. Sessions are individually audited. |

---

## 2. Core Process Flows

### Flow 1 — Document Ingestion (Admin-Triggered)

1. **HR Admin or Super Admin** selects a document (PDF or DOCX) and fills in metadata (document name, category, applicable roles, effective date, department scope) in the **Next.js UI**.
2. **Next.js UI** validates that file type is PDF or DOCX and that required metadata fields are populated before submitting. The UI shows a pending state immediately after submission.
3. **Next.js UI** sends a `POST /api/documents/upload` multipart request to the **ASP.NET Core API**, including the file and metadata in the request body.
4. **ASP.NET Core API** authenticates the request via **JWT middleware**, confirms the caller holds the HR Admin or Super Admin role (RBAC check), and rejects with `403 Forbidden` if the role is insufficient.
5. **ASP.NET Core API** validates metadata completeness and document size constraints. If validation fails, it returns `400 Bad Request` with field-level error messages.
6. **ASP.NET Core API** stores the raw file in the configured file store and writes a document record to **PostgreSQL** with status `Pending`.
7. **ASP.NET Core API** returns `202 Accepted` with a `documentId` and a polling or SignalR subscription endpoint. The UI does not block.
8. **ASP.NET Core API** enqueues an ingestion job in **Hangfire**, passing the `documentId`.
9. **Hangfire** picks up the job and invokes the **Ingestion Controller** in the background worker.
10. **Ingestion Controller** retrieves the raw file from file store and updates document status to `Processing` in **PostgreSQL**.
11. **Ingestion Controller** parses the document into raw text using the appropriate parser (PDF or DOCX). Parsing failures update status to `Failed` and write to the audit log.
12. **Ingestion Controller** passes raw text to the **Semantic Chunker** (part of the **Semantic Kernel** orchestration layer), which applies paragraph-aware semantic chunking, producing chunks with positional metadata (page number, section header, character offset).
13. **Semantic Kernel** calls **OpenAI text-embedding-3-small** to generate dense vector embeddings for each chunk. Each embedding call is retried up to three times with exponential backoff on transient API failures.
14. **Ingestion Controller** writes each chunk record (text, embedding vector, metadata) to **pgvector** in **PostgreSQL** and associates the chunk with the parent document record.
15. **Hangfire** updates document status to `Completed` in **PostgreSQL** upon successful completion.
16. **Notification Service** publishes an ingestion completion event via **SignalR**, which the **Next.js UI** receives in real time to display success state and updated document metadata.
17. If the Hangfire job fails after exhausting retries, the document status is set to `Failed`, the failure reason is written to **PostgreSQL** (audit log), and the **Notification Service** publishes a failure event via **SignalR** so the admin is informed without polling.
18. **Audit Logging Service** records a complete event trail for the ingestion: who uploaded, what document, at what time, the outcome, and any error details.

---

### Flow 2 — Query (User-Triggered, Real-Time)

1. **User** (Employee, Department Head, HR Admin, or Super Admin) types a natural-language question in the **Next.js UI** query interface and submits.
2. **Next.js UI** sends a `POST /api/query` request to the **ASP.NET Core API** with the question text, user context, and the current JWT in the Authorization header.
3. **ASP.NET Core API** validates the JWT via **JWT Middleware** and extracts the caller's role, user ID, and authorized document scope from token claims. Requests with invalid or expired tokens are rejected with `401 Unauthorized`.
4. **Query Controller** in the **ASP.NET Core API** normalizes the question: trims whitespace, strips control characters, and truncates if the question exceeds the configured character limit.
5. **Query Controller** constructs a cache key from the normalized question text and the caller's document scope hash, then issues a lookup against **Redis** (Semantic Cache). If a cached response exists and is within TTL, it is returned immediately, skipping retrieval and generation.
6. On a cache miss, **Query Controller** passes the normalized question and authorized document scope to the **Retrieval Service** (within **Semantic Kernel** orchestration).
7. **Retrieval Service** calls **OpenAI text-embedding-3-small** to embed the query.
8. **Retrieval Service** executes a hybrid retrieval against **pgvector**: a dense vector similarity search using the query embedding, and a BM25 keyword search over the same authorized document scope. Both searches are scoped to documents the caller is authorized to access.
9. **Re-ranking Service** applies a cross-encoder or reciprocal-rank fusion approach to merge and re-rank the dense and keyword results, producing a ranked candidate set.
10. **Confidence Threshold Evaluator** computes a retrieval confidence score based on the top-ranked chunk similarity scores. If the score falls below the configured threshold, the system does not call the LLM. It returns a structured abstention response: `{ "answer": null, "abstained": true, "reason": "No applicable policy found for this question within your document scope." }`. This response is logged and audited.
11. If confidence is above threshold, **Prompt Builder** constructs the LLM prompt. The prompt contains only the retrieved context chunks (with document name, section, and page metadata), the user's question, and an explicit system instruction: *"Answer only from the provided context. If the context does not contain an answer, respond with the abstention format. Do not use any knowledge outside the provided documents."*
12. **Query Controller** calls **OpenAI gpt-4o-mini** via **Semantic Kernel** with the constructed prompt. The response is streamed using Server-Sent Events (SSE).
13. **Citation Formatter** extracts source metadata from the retrieved chunks used in the prompt and assembles structured citations: `{ "documentName": "...", "section": "...", "pageNumber": ... }`. Citations are appended to the streamed response as a structured metadata block.
14. **Next.js UI** renders the streaming answer incrementally as SSE tokens arrive. Once the stream completes, it renders the citation block below the answer.
15. **Observability Logging Service** records the full query event: user ID, normalized question, retrieval scores, whether cache was hit, whether abstention was triggered, LLM model used, latency, and citation metadata.
16. **Audit Logging Service** appends a query audit record to **PostgreSQL** for compliance: user ID, timestamp, question hash, outcome (answered/abstained), and document IDs referenced.

---

### Flow 3 — Nightly Maintenance (Automated)

1. **Hangfire** triggers the nightly maintenance cron job at 01:00 Philippine Standard Time (PST), as configured by the Super Admin.
2. **Job Orchestrator** queries **PostgreSQL** for documents whose effective end date has passed, documents flagged for retirement by an HR Admin, and documents whose ingestion status has been stuck in `Processing` beyond the configured timeout window.
3. **Job Orchestrator** updates the status of stale or expired documents to `Retired` or `Stale` in **PostgreSQL**.
4. **Ingestion Controller** deletes the pgvector embeddings associated with all retired or invalidated document chunks from **pgvector**, preventing those chunks from appearing in future retrievals.
5. **Redis** cache entries associated with affected documents are invalidated by purging cache keys tagged with the affected document scope. Where tagging is not feasible, the affected scope's cache namespace is flushed.
6. **Evaluation Service** selects a random sample of recent answered queries (not abstentions) from the audit log in **PostgreSQL**.
7. **Evaluation Service** calls **Semantic Kernel** and **OpenAI** to compute RAG evaluation metrics for the sampled queries: faithfulness (does the answer match the retrieved context?), context recall (were the right chunks retrieved?), and answer relevance (does the answer address the question?).
8. **Evaluation Service** writes the computed metric scores and sample metadata to the **PostgreSQL** evaluation metrics table with a timestamp.
9. **Job Orchestrator** compares current metric averages against the configured quality thresholds. If any metric falls below its threshold (e.g., faithfulness < 0.85), it writes a quality degradation alert record to **PostgreSQL**.
10. **Notification Service** dispatches alert notifications via configured channels (email or internal dashboard flag) to all Super Admins and HR Admins, including the specific metric, its value, and the threshold breached.
11. The full nightly job result (documents retired, embeddings deleted, cache keys invalidated, metrics computed, alerts raised) is written to the **PostgreSQL** audit log.

---

### Flow 4 — User Feedback Loop

1. After the **Next.js UI** renders a completed answer, it displays a thumbs-up / thumbs-down feedback prompt beneath the response.
2. **User** submits a rating and an optional free-text comment.
3. **Next.js UI** sends a `POST /api/query/{queryId}/feedback` request to the **ASP.NET Core API** with the rating and comment.
4. **ASP.NET Core API** validates the JWT and confirms the user is the original submitter of the query (user ID in token matches query owner in audit log). Unauthorized feedback attempts return `403 Forbidden`.
5. **ASP.NET Core API** writes the feedback record to **PostgreSQL**, linked to the original query audit record and the document IDs cited in the answer.
6. Negative feedback (thumbs-down) triggers an optional flag on the query record in **PostgreSQL** for HR Admin review in the observability dashboard.
7. **Audit Logging Service** records the feedback submission event.

---

### Flow 5 — Admin Review Workflow

1. **HR Admin** or **Super Admin** opens the observability dashboard in the **Next.js UI** and navigates to the flagged queries view.
2. **Next.js UI** calls `GET /api/admin/queries/flagged` on the **ASP.NET Core API**.
3. **ASP.NET Core API** enforces RBAC: only HR Admin or Super Admin roles may access this endpoint.
4. **Query Controller** retrieves flagged query records from **PostgreSQL**, including the original question, retrieved chunks, generated answer, citations, and attached feedback.
5. **HR Admin** reviews the flagged response. If the answer was incorrect or the document was insufficient, the admin can trigger a document update or retirement using the standard document management flow.
6. The review action (reviewed, dismissed, escalated) is written to the **PostgreSQL** audit log.

---

## 3. User Stories, Business Rules, and Acceptance Criteria

---

### Epic 1: Document Management

---

**US-01: Upload a Company Policy Document**

**As an** HR Admin,
**I want to** upload a PDF or DOCX company policy document with metadata (name, category, applicable roles, department scope, effective date),
**so that** employees and department heads can query the policy through the AI assistant.

**Business Rules:**

- BR-01: Only HR Admin and Super Admin roles may upload documents.
- BR-02: Accepted file types are PDF and DOCX only. All other types are rejected at the API boundary.
- BR-03: The API must return `202 Accepted` immediately upon valid file receipt. The UI must not block waiting for ingestion to complete.
- BR-04: Every uploaded document must be assigned a department scope and applicable role set before ingestion proceeds.
- BR-05: A document upload must produce an immutable audit record in PostgreSQL containing uploader identity, timestamp, filename, and assigned metadata.

**Acceptance Criteria:**

- [ ] AC-01: Given an HR Admin is authenticated, when they upload a valid PDF with complete metadata, then the API returns `202 Accepted` with a `documentId` within 2 seconds.
- [ ] AC-02: Given an HR Admin uploads a file with type `.xlsx`, then the API returns `400 Bad Request` with an error specifying the unsupported file type.
- [ ] AC-03: Given a valid upload is submitted, when the background job completes, then the document status in PostgreSQL transitions from `Pending` to `Processing` to `Completed`.
- [ ] AC-04: Given an Employee is authenticated, when they attempt `POST /api/documents/upload`, then the API returns `403 Forbidden`.
- [ ] AC-05: Given a document upload completes, then an audit record exists in PostgreSQL with uploader ID, timestamp, document name, and final status.

---

**US-02: View Document Ingestion Status**

**As an** HR Admin,
**I want to** see the real-time ingestion status of documents I have uploaded,
**so that** I know when documents are ready for querying without refreshing the page.

**Business Rules:**

- BR-06: Ingestion status values are: `Pending`, `Processing`, `Completed`, `Failed`.
- BR-07: Status updates must be pushed to the admin's browser via SignalR within 5 seconds of state change in PostgreSQL.
- BR-08: A `Failed` status must include a human-readable reason visible to the uploading admin.

**Acceptance Criteria:**

- [ ] AC-06: Given an HR Admin has uploaded a document, when ingestion begins, then the document list in the UI updates to `Processing` via SignalR without a page reload.
- [ ] AC-07: Given ingestion completes successfully, then the UI updates to `Completed` and the document becomes available for querying.
- [ ] AC-08: Given the background worker encounters a parsing failure after all retries are exhausted, then the document status is set to `Failed`, the reason is displayed to the HR Admin in the UI, and a SignalR notification is delivered.

---

**US-03: Retire a Document**

**As an** HR Admin,
**I want to** retire a document that is no longer current policy,
**so that** employees cannot receive answers grounded in outdated information.

**Business Rules:**

- BR-09: Only HR Admin and Super Admin may retire documents.
- BR-10: Retiring a document must remove all associated pgvector embeddings and invalidate Redis cache entries scoped to that document.
- BR-11: Retired documents must not appear in retrieval results for any role.
- BR-12: Retirement must be logged in the audit trail with the actor's identity and timestamp.

**Acceptance Criteria:**

- [ ] AC-09: Given an HR Admin retires a document, when a user subsequently queries a topic exclusively covered in that document, then the system returns an abstention response (not a hallucinated answer from the retired document).
- [ ] AC-10: Given a document is retired, then its pgvector embeddings are deleted within the next nightly maintenance run or immediately if triggered manually.
- [ ] AC-11: Given a Department Head attempts `DELETE /api/documents/{id}`, then the API returns `403 Forbidden`.
- [ ] AC-12: Given a document is retired, then the audit log contains the actor's user ID, document ID, and retirement timestamp.

---

### Epic 2: AI Query Interface

---

**US-04: Query the AI Assistant**

**As an** Employee,
**I want to** ask a natural-language question about Philippine labor law or company policy,
**so that** I receive a cited, policy-grounded answer without reading dense regulation documents.

**Business Rules:**

- BR-13: The LLM must be called only when retrieval confidence meets or exceeds the configured threshold. Below the threshold, the system must return a structured abstention response without invoking the LLM.
- BR-14: Every LLM-generated answer must include at minimum one citation containing document name, section, and page number.
- BR-15: The LLM prompt must instruct the model to answer only from the retrieved context. The model must not use parametric knowledge to supplement an answer.
- BR-16: Query scope must be enforced at retrieval time: an Employee may only receive answers derived from documents within their authorized scope.

**Acceptance Criteria:**

- [ ] AC-13: Given an Employee submits a question covered by an ingested company policy document, then the response includes a citation with document name, section, and page number.
- [ ] AC-14: Given an Employee submits a question with no matching policy in their document scope, then the system returns `{ "answer": null, "abstained": true, "reason": "No applicable policy found for this question within your document scope." }` and does not call the LLM.
- [ ] AC-15: Given a valid query, then the first answer tokens appear in the UI within 3 seconds of submission under normal load.
- [ ] AC-16: Given an Employee queries a topic only available in a document scoped to HR Admin, then the Employee's query does not retrieve or surface content from that document.

---

**US-05: Receive Streamed Answers**

**As an** Employee,
**I want to** see the answer stream into the UI progressively,
**so that** I receive feedback quickly and do not wait for the full response before reading.

**Business Rules:**

- BR-17: The backend must stream the LLM response using SSE. The frontend must render tokens as they arrive.
- BR-18: If the stream is interrupted before completion, the UI must display a partial-answer warning and prompt the user to retry.

**Acceptance Criteria:**

- [ ] AC-17: Given a valid query, then the answer begins rendering in the Next.js UI before the LLM has finished generating the full response.
- [ ] AC-18: Given a network interruption during streaming, then the UI displays a visible error state indicating the response was incomplete, and a retry option is presented.

---

**US-06: Receive an Abstention Response**

**As an** Employee,
**I want to** receive a clear message when the assistant cannot find an applicable policy,
**so that** I know I need to contact HR directly rather than acting on a potentially incorrect answer.

**Business Rules:**

- BR-19: Abstention responses must be structurally distinct from answered responses. They must never contain fabricated policy text.
- BR-20: Abstention events must be logged in the audit trail with the user ID, question hash, and timestamp.

**Acceptance Criteria:**

- [ ] AC-19: Given an Employee asks a question with no retrievable policy context, then the UI renders an abstention message in a visually distinct format (not as a regular answer card).
- [ ] AC-20: Given an abstention occurs, then the audit log contains the query event with `outcome = abstained`.
- [ ] AC-21: Given multiple consecutive abstentions on the same question by different users, then the flagged queries dashboard in the admin view shows the question as a candidate for policy gap review.

---

**US-07: Provide Feedback on an Answer**

**As an** Employee,
**I want to** rate the usefulness of an AI answer,
**so that** HR Admins can identify incorrect or insufficient policy responses for review.

**Business Rules:**

- BR-21: Feedback can only be submitted by the user who received the original answer.
- BR-22: Negative feedback (thumbs-down) must flag the query record for admin review without modifying the original answer or audit record.

**Acceptance Criteria:**

- [ ] AC-22: Given an Employee submits a thumbs-down rating, then the query is flagged in the HR Admin's review queue.
- [ ] AC-23: Given a Department Head attempts to submit feedback on another user's query, then the API returns `403 Forbidden`.
- [ ] AC-24: Given feedback is submitted, then a feedback record is written to PostgreSQL linked to the original query audit record.

---

### Epic 3: Authentication and Authorization

---

**US-08: Authenticate via JWT**

**As a** user of any role,
**I want to** authenticate using a JWT issued by the identity provider,
**so that** my session is secure and my role-based document access is enforced without additional lookups per request.

**Business Rules:**

- BR-23: All API endpoints except the health check endpoint require a valid, non-expired JWT in the `Authorization: Bearer` header.
- BR-24: JWT claims must include: user ID, role, and authorized document scope. These claims must be validated server-side on every request.
- BR-25: Tokens with expired signatures must be rejected with `401 Unauthorized`. Tokens with insufficient role claims must be rejected with `403 Forbidden`.

**Acceptance Criteria:**

- [ ] AC-25: Given a user submits a request with an expired JWT, then the API returns `401 Unauthorized` and the UI redirects to the login screen.
- [ ] AC-26: Given an Employee submits a request to an HR Admin endpoint, then the API returns `403 Forbidden` regardless of JWT validity.
- [ ] AC-27: Given a valid JWT is presented, then the request is authorized within the JWT middleware without a database lookup on every request.

---

**US-09: Enforce Document Scope at Retrieval**

**As a** Super Admin,
**I want to** ensure each user's query only retrieves documents within their authorized scope,
**so that** confidential HR or department-specific documents are not exposed to unauthorized employees.

**Business Rules:**

- BR-26: The document scope filter must be applied at the pgvector retrieval query level, not post-retrieval.
- BR-27: A user's document scope is derived from their JWT claims and is not modifiable by the user.
- BR-28: Changing a user's role must immediately affect their next authenticated session's retrieval scope.

**Acceptance Criteria:**

- [ ] AC-28: Given an Employee's JWT does not include a document marked as HR Admin-only, when the Employee submits a query, then no chunk from that document appears in the retrieved context or the generated answer.
- [ ] AC-29: Given an HR Admin's document scope is audited via the admin dashboard, then the scope matches the JWT claims for that role exactly.
- [ ] AC-30: Given an Employee is promoted to Department Head (role updated in the identity provider), when they re-authenticate, then their next query session applies Department Head scope.

---

### Epic 4: Observability and RAG Quality

---

**US-10: Monitor Ingestion Status via Dashboard**

**As an** HR Admin,
**I want to** view the ingestion status of all documents I manage on the admin dashboard,
**so that** I can proactively identify failed ingestions and take corrective action.

**Business Rules:**

- BR-29: The admin dashboard must show per-document status, file name, uploader, upload timestamp, and last status change timestamp.
- BR-30: Failed documents must be visually distinct (e.g., red status indicator) and show the failure reason.

**Acceptance Criteria:**

- [ ] AC-31: Given an HR Admin opens the dashboard, then all documents they uploaded are listed with current status and timestamp.
- [ ] AC-32: Given a document ingestion fails, then the dashboard shows `Failed` status with the reason within 10 seconds of job failure via SignalR.
- [ ] AC-33: Given a Super Admin opens the dashboard, then they can see all documents across all uploaders, not only their own.

---

**US-11: View RAG Quality Metrics**

**As a** Super Admin,
**I want to** view nightly RAG evaluation metrics (faithfulness, context recall, answer relevance) on the observability dashboard,
**so that** I can detect quality degradation and decide whether to escalate to a more capable model.

**Business Rules:**

- BR-31: RAG evaluation metrics must be computed nightly on a random sample of answered queries.
- BR-32: If faithfulness scores average below 0.85 over three consecutive nightly runs, the system must automatically escalate generation from `gpt-4o-mini` to `gpt-4o` and record the escalation event.
- BR-33: Metric history must be retained in PostgreSQL for a minimum of 90 days.

**Acceptance Criteria:**

- [ ] AC-34: Given nightly maintenance completes, then the dashboard displays updated faithfulness, context recall, and answer relevance scores for the most recent evaluation run.
- [ ] AC-35: Given faithfulness falls below 0.85 for three consecutive nights, then the system logs an escalation event and subsequent queries use `gpt-4o` until metrics recover above threshold.
- [ ] AC-36: Given a Super Admin views metric history, then metrics for the past 90 days are available in the dashboard.
- [ ] AC-37: Given an Employee accesses the system, then they have no access to the observability dashboard or any metrics endpoints.

---

**US-12: Receive Quality Degradation Alerts**

**As a** Super Admin,
**I want to** receive an alert when any RAG quality metric drops below its threshold,
**so that** I can investigate and take action before users experience degraded responses.

**Business Rules:**

- BR-34: Alerts must be generated and persisted in PostgreSQL within the nightly maintenance job run.
- BR-35: Alert notifications must identify the specific metric that breached threshold, its current value, and the threshold value.

**Acceptance Criteria:**

- [ ] AC-38: Given a nightly run detects context recall below threshold, then an alert record is created in PostgreSQL and all Super Admins and HR Admins receive notification via the configured channel.
- [ ] AC-39: Given no threshold breach occurs, then no alert is generated or dispatched.
- [ ] AC-40: Given an alert is generated, then it is visible in the observability dashboard under an "Active Alerts" section.

---

## 4. Definition of Done

| Phase | Done When |
|---|---|
| **Phase 1: AI Core** | The RAG pipeline is operational end-to-end: a user can submit a question, hybrid retrieval returns ranked chunks from pgvector, confidence thresholding correctly triggers abstention when no applicable policy is found, the LLM generates a grounded answer with citations, and all three RAG evaluation metrics (faithfulness, context recall, answer relevance) produce valid scores on a test query set with faithfulness >= 0.85. |
| **Phase 2: Streaming Interface and Security** | The Next.js UI streams answers via SSE with visible progressive rendering, JWT authentication and RBAC enforcement are verified with both positive and negative test cases for every role and every protected endpoint, document scope filtering correctly excludes out-of-scope documents for all role combinations, and the abstention response is rendered in a visually distinct format in the UI. |
| **Phase 3: Resilient Background Processing** | Document ingestion runs entirely in Hangfire background jobs with the API returning `202 Accepted` within 2 seconds of upload, transient OpenAI embedding failures are retried with exponential backoff and do not result in job failure on first error, failed ingestion jobs set document status to `Failed` with a reason and notify the admin via SignalR, nightly maintenance jobs run successfully at the configured cron time and produce audit log entries, and Redis cache is invalidated correctly when documents are retired. |
| **Phase 4: Production Deployment** | All containers are packaged as Docker images and deployed via GitHub Actions CI/CD to the production environment, all environment-specific configuration is externalized to environment variables and secrets (no hardcoded credentials), the observability dashboard is accessible to Super Admins and HR Admins with live data from the production database, RAG evaluation metrics from at least one nightly production run are visible in the dashboard, and the system sustains a p95 query response time of <= 5 seconds under representative concurrent user load. |

---

## 5. Assumptions and Open Questions

### Confirmed Assumptions

- **A-01:** The system is deployed as a single-tenant installation per company. Multi-tenant isolation between separate organizations is not a Phase 1 requirement; each deployment serves one company.
- **A-02:** Philippine labor law source documents (DOLE Labor Code, RA 11210, RA 8187, RA 8972) are uploaded manually by the HR Admin or Super Admin during initial system setup. There is no automated regulatory feed.
- **A-03:** The identity provider (authentication system) is external and issues JWTs containing role, user ID, and document scope claims. The system validates these tokens but does not manage user authentication itself.
- **A-04:** The system is internal-use only and is not exposed to the public internet. Network perimeter controls are assumed to exist.
- **A-05:** The default confidence threshold for abstention is set to 0.75 (cosine similarity score of the top-ranked retrieved chunk). This is configurable by the Super Admin but defaults to 0.75.
- **A-06:** Document volume per deployment is expected to be in the low hundreds (fewer than 500 documents), consistent with an SME or BPO company policy library.
- **A-07:** All users interact with the system in English or Filipino (Tagalog). The embedding model and LLM must handle mixed-language queries and documents.
- **A-08:** gpt-4o-mini is the default generation model. Escalation to gpt-4o occurs automatically when faithfulness averages below 0.85 for three consecutive nightly evaluations.
- **A-09:** The file store for raw uploaded documents is a local or cloud-mounted volume. Object storage (e.g., Azure Blob Storage or S3) may be introduced in a later phase but is not required for Phase 1.
- **A-10:** The configured cron schedule for nightly maintenance is 01:00 Philippine Standard Time (UTC+8).

### Open Questions

- **OQ-01:** Is there an existing identity provider (e.g., Azure AD, Okta, or a custom system) that issues JWTs? If so, what claims format and JWKS endpoint will be used? This affects JWT middleware configuration and the structure of role/scope claims in the token.
- **OQ-02:** Should the Department Head scope be defined per department (e.g., only Finance department policies) or should all Department Heads access all company-wide policies? The current model assumes company-wide access plus labor law; clarification may add per-department document tagging requirements.
- **OQ-03:** Is the system expected to support mixed-language queries (English and Filipino) in a single message? If so, are queries expected to be answered in the same language as the question, or always in English?
- **OQ-04:** What is the expected maximum document size (in pages or MB) per upload? This affects chunking time estimates, Hangfire job timeout configuration, and file store sizing.
- **OQ-05:** What is the expected alert delivery channel for nightly quality degradation alerts — email, internal dashboard notification only, or integration with a tool like Slack or Teams?
- **OQ-06:** Is there a maximum number of concurrent users expected during peak usage (e.g., payroll period when leave and overtime queries spike)? This affects Redis cache sizing, connection pool settings, and whether SignalR needs horizontal scale-out.
- **OQ-07:** Should the system support document versioning (uploading a new version of an existing policy without losing history of the previous version), or should updating a policy always retire the old document and upload a new one?
