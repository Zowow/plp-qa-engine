# 01 — Product Overview

## Product Name
**Philippine Labor Policy Q&A Engine (PLP-QA)**

## Problem Statement
Employees at Philippine SMEs and BPOs need quick, accurate answers to questions about labor law (DOLE Labor Code, RA 11210, RA 8187, RA 8972) and internal company policy. Today they must read dense regulatory documents or wait for HR to respond. Incorrect self-interpretation creates legal and HR liability. The system replaces manual lookup with an AI assistant that answers exclusively from curated, ingested policy documents and abstains when no applicable policy exists.

## Primary Users

| Role | Access Level | Key Activities |
|---|---|---|
| **Super Admin** | Full | Platform governance, role management, system configuration, all audit/metric views, all document access |
| **HR Admin** | High | Upload/manage policy documents, view ingestion status and query logs, review flagged queries |
| **Department Head** | Read-only | Query the assistant; results filtered to department-scoped + labor law docs |
| **Employee** | Read-only | Query the assistant; results filtered to employee-accessible + labor law docs |

## Primary Business Outcome
Reduce HR query burden by enabling employee self-service for common labor law and policy questions — while guaranteeing answers are grounded in approved documents and never fabricated.

## In-Scope Functionality
- PDF and DOCX document upload with metadata (name, category, roles, department, effective date)
- Async document ingestion: parsing → semantic chunking → embedding → pgvector storage
- Natural-language Q&A with hybrid retrieval (dense + BM25), confidence thresholding, and abstention
- Streamed LLM answers via SSE with structured citations (document, section, page)
- RBAC-scoped retrieval: document scope enforced at SQL level from JWT claims
- Semantic caching (Redis) keyed by question + scope hash
- User feedback (thumbs-up / thumbs-down) with admin review queue
- Real-time ingestion status via SignalR
- Nightly maintenance: document expiry, embedding cleanup, cache invalidation
- Nightly RAG evaluation: faithfulness, context recall, answer relevance
- Automatic model escalation (gpt-4o-mini → gpt-4o) when faithfulness < 0.85 for 3 nights
- Admin observability dashboard: ingestion status, flagged queries, RAG metrics, alerts
- Immutable audit logging for all state-changing events

## Out-of-Scope Functionality
- Multi-tenant isolation between separate organizations (single-tenant per deployment)
- Automated regulatory feed from DOLE or government agencies
- User account management / identity provider (external; JWT validation only)
- Public internet exposure (internal-use only)
- OCR for scanned image PDFs
- Document versioning (update = retire old + upload new)
- Distributed tracing / external APM integration (Phase 1)
- Object storage (S3/Blob) — local/mounted volume in Phase 1

## Core User Journeys

1. **HR Admin uploads a policy document** → fills metadata → submits → receives 202 → watches real-time status via SignalR → document becomes queryable on completion.
2. **Employee asks a question** → types natural-language query → receives streamed, cited answer or a clear abstention message.
3. **Employee provides feedback** → rates answer thumbs-up/down → negative feedback flags query for HR Admin review.
4. **HR Admin reviews flagged queries** → opens dashboard → sees question, answer, citations, feedback → decides to dismiss, escalate, or update documents.
5. **Nightly maintenance runs** → retires expired documents → cleans embeddings → invalidates cache → evaluates RAG quality → alerts on degradation.
6. **Super Admin configures system** → adjusts confidence threshold, views metrics, manages escalation status.

## Roles and Permissions Summary

| Permission | Super Admin | HR Admin | Dept Head | Employee |
|---|:---:|:---:|:---:|:---:|
| Query AI assistant | ✅ | ✅ | ✅ | ✅ |
| Upload / manage documents | ✅ | ✅ | ❌ | ❌ |
| Retire documents | ✅ | ✅ | ❌ | ❌ |
| View admin dashboard | ✅ | ✅ (limited) | ❌ | ❌ |
| View all tenants/departments | ✅ | ❌ | ❌ | ❌ |
| Review flagged queries | ✅ | ✅ | ❌ | ❌ |
| View RAG quality metrics | ✅ | ✅ | ❌ | ❌ |
| Edit system configuration | ✅ | ❌ | ❌ | ❌ |
| View other users' query logs | ✅ | ✅ (own scope) | ❌ | ❌ |

## Key Domain Terms / Glossary

| Term | Definition |
|---|---|
| **Abstention** | Structured response returned when retrieval confidence is below threshold — no LLM call is made |
| **Confidence Threshold** | Cosine similarity score (default 0.75) of the top-ranked chunk; below this, the system abstains |
| **Chunk** | A 400–600 token segment of a parsed document, with positional metadata |
| **Dense Retrieval** | pgvector cosine similarity search over embedding vectors |
| **BM25 Retrieval** | PostgreSQL full-text keyword search over chunk text |
| **RRF (Reciprocal-Rank Fusion)** | Algorithm merging dense and keyword result sets into a single ranked list |
| **Faithfulness** | RAG metric: does the LLM answer's claims appear in the retrieved context? |
| **Context Recall** | RAG metric: were the correct policy chunks retrieved? |
| **Answer Relevance** | RAG metric: does the answer address the user's question? |
| **Model Escalation** | Automatic switch from gpt-4o-mini to gpt-4o when faithfulness degrades |
| **Document Scope** | The set of document IDs a user is authorized to access, derived from JWT claims |
| **Ingestion** | Background pipeline: parse → chunk → embed → store in pgvector |

## Critical Product Constraints
- **No hallucination**: The LLM must never answer from parametric knowledge. Abstention is mandatory when context is insufficient.
- **RBAC at retrieval**: Document scope filtering happens in the SQL WHERE clause, never post-retrieval.
- **Immutable audit trail**: Every query, upload, feedback, and admin action produces an append-only audit record.
- **Citations required**: Every non-abstained answer must include at least one structured citation.
- **No blocking uploads**: The API must return 202 Accepted within 2 seconds; ingestion runs asynchronously.
- **Mixed-language support**: Must handle English and Filipino (Tagalog) queries and documents.

## Success Criteria

| Phase | Done When |
|---|---|
| **Phase 1: AI Core** | RAG pipeline end-to-end: query → retrieval → abstention/answer with citations; faithfulness ≥ 0.85 |
| **Phase 2: Streaming + Security** | SSE streaming, JWT/RBAC verified for all roles and endpoints, scope filtering correct, abstention UI distinct |
| **Phase 3: Background Processing** | Hangfire ingestion with 202 response, retry with backoff, SignalR status, nightly maintenance, cache invalidation |
| **Phase 4: Production** | Docker CI/CD via GitHub Actions, externalized config, dashboard live, p95 query ≤ 5s |

## Assumptions
- Single-tenant deployment per company (A-01).
- Philippine labor law docs uploaded manually by admin during setup (A-02).
- Identity provider is external; system validates JWTs only (A-03).
- Internal-use only; not public internet (A-04).
- Default confidence threshold: 0.75 (A-05).
- Document volume < 500 per deployment (A-06).
- English and Filipino language support expected (A-07).
- gpt-4o-mini default, with auto-escalation to gpt-4o (A-08).
- Local/mounted file store for raw documents in Phase 1 (A-09).
- Nightly maintenance at 01:00 PST (A-10).

## Open Questions
- **OQ-01:** Identity provider details — existing provider? Claims format? JWKS endpoint?
- **OQ-02:** Department Head scope — per-department or company-wide access?
- **OQ-03:** Mixed-language queries — answer in query language or always English?
- **OQ-04:** Maximum document size per upload (pages/MB)?
- **OQ-05:** Alert delivery channel — email, dashboard only, or Slack/Teams?
- **OQ-06:** Peak concurrent users — affects Redis, connection pool, SignalR scaling.
- **OQ-07:** Document versioning — retire-and-replace or version history?
