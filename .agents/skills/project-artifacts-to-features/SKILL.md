---
name: project-artifacts-to-features
description: Turn existing artifacts (epics, user stories, rules, DoD) into a structured, prioritized feature backlog in a single markdown file. Use when you want AI to derive a feature map from artifacts before slicing individual features into PRD slices and issues.
---

# project-artifacts-to-features

## Quick start
Use this skill after `artifacts.md` exists and before `project-to-prd-slice`. It reads your product artifacts and produces a **features-backlog.md** file: a structured list of features/initiatives, each with an ID, description, priority, linked epics/stories, and notes on whether it is ready to slice.

You will later call `project-to-prd-slice` with a chosen **feature ID or name** from this backlog so that slicing stays focused on a single feature.

## Inputs
- `artifacts.md` – epics, user stories, business rules, acceptance criteria, definition of done. [file:1]
- Optional: `01-product-overview.md` – product goals, primary users, constraints.
- Optional: `system-architecture.md` – architecture constraints that affect feature grouping or feasibility.

## Process
1. **Scan product artifacts**  
   1.1. Read epics and user stories in `artifacts.md`.  
   1.2. Identify recurring themes, user journeys, and system capabilities (e.g., document ingestion, employee query, authentication & RBAC, observability). [file:1][web:123]  
   1.3. Note constraints and invariants (RBAC, RAG, abstention, citations, performance, reliability) that affect how features should be grouped. [file:1]

2. **Group stories into features**  
   2.1. Cluster related user stories into coherent features or initiatives.  
   2.2. For each cluster, define a feature with:
        - a feature ID (e.g., `F-001`, `F-002`),
        - a short name (e.g., “Authentication & RBAC”, “Document Ingestion Pipeline”),
        - a one-paragraph description,
        - primary roles (e.g., Employee, HR Admin, Super Admin),
        - main user/business outcome. [file:1]  
   2.3. Ensure each feature is a meaningful unit of value, not just a technical sub-component.

3. **Link features to artifacts**  
   3.1. For each feature, list the epics and user stories from `artifacts.md` that it covers.  
   3.2. Note any business rules or acceptance criteria that are especially relevant to this feature (e.g., abstention behavior, citation requirements, RBAC rules). [file:1]

4. **Apply architecture-informed constraints (optional)**  
   4.1. If `system-architecture.md` is provided, check for:
        - dependencies between components,
        - technical prerequisites (e.g., async ingestion, streaming, RAG infra). [file:1]  
   4.2. Use those constraints to:
        - flag features that rely on shared infrastructure (e.g., ingestion before query),
        - note features that should come after core architecture is in place,
        - add “technical notes” per feature.

5. **Assign rough priority**  
   5.1. Use product goals and constraints from `artifacts.md` / `01-product-overview.md` to classify each feature as:
        - **Now** – core value, first slices.  
        - **Next** – follow-ups that build on core capabilities.  
        - **Later** – optimizations, advanced features, nice-to-haves. [web:123]  
   5.2. Consider impact, risk reduction, dependencies, and technical feasibility.

6. **Assess readiness for slicing**  
   6.1. For each feature, decide whether it is **Ready to slice** or **Needs clarification**.  
   6.2. “Ready to slice” means the feature has:
        - clear user outcomes,  
        - linked user stories and constraints,  
        - no major unanswered domain questions.  
   6.3. “Needs clarification” means the feature has open questions that would materially affect implementation (good candidates for `project-domain-model`).

7. **Suggest first slice candidates**  
   7.1. For features marked “Ready to slice,” suggest one or two candidate first slices (e.g., “MVP login + RBAC guard for Employee,” “Basic ingestion of a single policy document”).  
   7.2. These suggestions are hints for future calls to `project-to-prd-slice`.

## Output
Produce **one markdown file** named something like `features-backlog.md` with sections:

### 1. Backlog overview
- Short summary of the product and architecture context used.
- Explanation of the priority categories (Now / Next / Later).

### 2. Feature list
For each feature, include a structured block such as:

```md
## F-001 – Authentication & RBAC

**Priority:** Now  
**Ready to Slice:** Yes  
**Roles:** Employee, HR Admin, Super Admin  

**Description:**  
[Short paragraph describing the feature’s goal and outcome.]

**Linked Epics / User Stories:**  
- Epic X: [title or ID]  
- US-123: [short title]  
- US-124: [short title]

**Key Constraints:**  
- Enforce role-based access control on all protected operations.  
- Ensure JWT/OAuth behavior matches architecture and security requirements.  
- Log failed auth attempts for observability.

**Technical Notes (from system-architecture):**  
- Authentication is handled by [backend auth component].  
- RBAC must constrain retrieval scope for policies.[1]

**First Slice Suggestions:**  
- Slice 1: “Employee login + RBAC guard for query endpoint.”  
- Slice 2: “HR Admin login + access to ingestion dashboard.”
```

Repeat a similar block for each feature (`F-002`, `F-003`, ...), including:

- ID  
- Name  
- Priority (Now / Next / Later)  
- Ready to Slice (Yes/No)  
- Roles  
- Description  
- Linked epics/stories  
- Key constraints  
- Technical notes (optional)  
- First slice suggestions  
- Assumptions  
- Open questions

### 3. Assumptions and open questions
- Global assumptions across features.
- Aggregated open questions that may need `project-domain-model` or stakeholder input.

### 4. Recommended next steps
- Features to slice first with `project-to-prd-slice` (IDs and names).  
- Features to clarify with `project-domain-model`.  
- Any sequencing recommendations based on architecture/infrastructure dependencies.

## Guardrails
- Do not invent features that contradict `artifacts.md`; base clusters on existing epics and user stories. [file:1]  
- If product goals or constraints are unclear, flag them as open questions instead of guessing.  
- Keep features user- and outcome-centric, not purely technical.  
- Keep prioritization coarse (Now / Next / Later); detailed sequencing happens in later skills.  
- When architecture is provided, use it to inform grouping and ordering, but do not override product intent.