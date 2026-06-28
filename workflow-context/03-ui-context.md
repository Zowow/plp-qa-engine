# 03 — UI Context

## Product Surfaces / Pages

| Surface | Accessible By | Purpose |
|---|---|---|
| **Query Interface** | All authenticated roles | Natural-language question input, streamed answer display, citation rendering, feedback prompt |
| **Document Upload** | HR Admin, Super Admin | File selection (PDF/DOCX), metadata form, submission with real-time status tracking |
| **Document Management List** | HR Admin, Super Admin | View all documents with status, filter/search, retire documents |
| **Ingestion Status Dashboard** | HR Admin (own docs), Super Admin (all docs) | Per-document status with real-time SignalR updates |
| **Flagged Queries Review** | HR Admin, Super Admin | Queue of thumbs-down queries with question, answer, citations, feedback comment |
| **RAG Quality Metrics Dashboard** | Super Admin, HR Admin (limited) | Nightly metric scores, 30-day trend chart, active alerts |
| **System Configuration** | Super Admin only | Edit confidence threshold, view/toggle active model, escalation status |
| **Login / Auth Redirect** | All | Redirect to external identity provider; handle token receipt |

## User-Facing Workflows

### Query Workflow
1. User types question in text input → submits.
2. UI opens SSE connection → renders answer tokens progressively as they arrive.
3. On stream completion: render citation block below answer.
4. Display feedback prompt (thumbs-up / thumbs-down + optional comment).

### Document Upload Workflow
1. Admin selects file → fills metadata form (name, category, roles, department, effective date).
2. Client-side validation: file type (PDF/DOCX only), required fields populated.
3. Submit → loading state → API returns 202 → show "Pending" status in document list.
4. SignalR pushes status updates: `Pending` → `Processing` → `Completed` or `Failed`.
5. On `Completed`: document row updates without page reload.
6. On `Failed`: display failure reason inline.

### Document Retirement Workflow
1. Admin selects document → confirms retirement action.
2. API processes retirement → status updates to `Retired`.
3. Embeddings removed; cache invalidated (immediate or nightly).

### Feedback Submission Workflow
1. User clicks thumbs-up or thumbs-down on a completed answer.
2. Optional: user types a free-text comment.
3. Submit → confirmation state.
4. Thumbs-down → query flagged for admin review queue.

### Admin Flagged Query Review Workflow
1. Admin opens flagged queries view → sees list of thumbs-down queries.
2. Each entry shows: original question, answer, citations, retrieved chunks, user feedback.
3. Admin takes action: reviewed, dismissed, or escalated.
4. Action recorded in audit log.

## Form Behavior Expectations

### Document Upload Form
- **Required fields**: Document name, category, applicable roles, department scope, effective date.
- **File type validation**: Accept only `.pdf` and `.docx`; reject all others with inline error before submission.
- **File size validation**: Max 50 MB; show error immediately if exceeded.
- **Submit button**: Disabled until all required fields are populated and file is valid.
- **After submission**: Button becomes non-interactive; loading indicator shown; status updates arrive via SignalR.

### Query Input
- **Character limit**: 1,000 characters (enforced both client-side and server-side).
- **Empty submission**: Prevented (submit button disabled when input is empty/whitespace-only).
- **While streaming**: Input is disabled to prevent concurrent query submissions.

### Feedback Form
- **Rating**: Required (thumbs-up or thumbs-down).
- **Comment**: Optional free text.
- **Ownership**: Feedback can only be submitted by the user who received the answer.

## Error State Expectations

| Error Scenario | UI Behavior |
|---|---|
| Expired or invalid JWT | Redirect to login screen; show session-expired message |
| `403 Forbidden` (insufficient role) | Display role-based access denied message; do not show restricted content |
| `400 Bad Request` (validation error) | Show field-level inline errors on the form |
| `503 Service Unavailable` (OpenAI down) | Display "assistant temporarily unavailable" message with retry option |
| SSE stream interrupted mid-response | Show partial-answer warning with visual indicator; present retry button |
| SignalR connection lost | Silently degrade; show manual refresh prompt on dashboard |
| Upload of unsupported file type | Inline error on file picker; prevent form submission |
| Document ingestion failed | Red status indicator on document row; failure reason text visible |

## Empty / Loading / Success State Expectations

### Empty States
- **No documents uploaded yet**: Informational message with a CTA to upload first document.
- **No query history**: Clean query interface with placeholder text suggesting example questions.
- **No flagged queries**: "No flagged queries to review" message.
- **No metrics data**: "No evaluation data available yet" with note about nightly schedule.

### Loading States
- **Query submitted**: Streaming indicator (typing dots / progress cursor) while waiting for first SSE token.
- **Document uploading**: Upload progress indicator → transitions to "Pending" status.
- **Dashboard loading**: Skeleton loaders or loading spinners for data panels.

### Success States
- **Query answered**: Answer rendered with citations below; feedback prompt visible.
- **Document ingested**: Status changes to `Completed` with green indicator; "Ready for querying" confirmation.
- **Feedback submitted**: Brief confirmation (e.g., toast notification or checkmark).
- **Document retired**: Status updated to `Retired`; visual distinction (e.g., muted row).

## Access-Control-Sensitive UI Behavior
- **Upload/Retire buttons**: Render only for HR Admin and Super Admin; do not show disabled buttons to unauthorized roles.
- **Admin dashboard navigation**: Menu item visible only to HR Admin and Super Admin.
- **System configuration panel**: Visible and editable only for Super Admin.
- **Other users' query logs**: Never shown to Employee or Department Head.
- **Observability metrics endpoints**: Protected; Employee receives no access indication.
- **Scope mismatch**: If a user queries a topic only in HR-scoped documents, they receive an abstention — never a "this document exists but you can't see it" hint.

## Citation Display Requirements
- Citations are rendered as a structured list below the answer, not inline within the answer text.
- Each citation displays: **document name**, **section** (if available), **page number**.
- Citations are ordered by their chunk's position in the prompt context.
- If `citations_incomplete` flag is set, display a subtle note: "Some source references may be incomplete."
- Citations are read-only; no link to the original document file (no document viewer in Phase 1).

## Streaming Response UI Behavior
- **SSE consumption**: Answer tokens render incrementally as they arrive from the server.
- **First token target**: < 3 seconds from submission.
- **Progressive rendering**: Text appends smoothly; no flashing or layout shifts.
- **Completion**: A `[DONE]` sentinel signals stream end; UI transitions to complete state.
- **Error during stream**: `[ERROR]` event → display partial answer warning + retry button.
- **Abstention**: Delivered as a single SSE event; rendered as a distinct "no policy found" card — not as a regular answer.

## Dashboard / Administration UI Needs

### Ingestion Status View
- Per-document table: name, file type, uploader, upload time, status, last status change.
- `Failed` status: red indicator + failure reason displayed.
- Real-time updates via SignalR.
- HR Admin sees own uploads; Super Admin sees all.

### Flagged Query Review View
- List of queries with thumbs-down feedback.
- Each entry: question, answer, citations, chunks retrieved, feedback comment.
- Actions: reviewed, dismissed, escalated.

### RAG Quality Metrics View
- Latest run scores: faithfulness, context recall, answer relevance.
- 30-day trend chart.
- Active alerts section (metric, value, threshold, breach count).
- 90-day metric history accessible.

### System Configuration View (Super Admin Only)
- Current active model (gpt-4o-mini / gpt-4o).
- Confidence threshold (editable).
- Escalation status (active/inactive).
- Maintenance schedule.

## Design Tokens and Palette

### UI Component Library
**shadcn/ui** — built on Radix UI primitives with Tailwind CSS styling. All UI components should use shadcn/ui components where available (Button, Input, Card, Dialog, Table, Tabs, Badge, Toast, Skeleton, etc.). Custom components should follow shadcn/ui conventions and integrate with the same theming system.

### Color Palette

| Token | Light Mode | Dark Mode | Usage |
|---|---|---|---|
| **Background** | `#FFFFFF` | `#121212` | Page background, root-level container |
| **Surface** | `#F1F5F9` | `#1C1E20` | Cards, panels, elevated containers, sidebar backgrounds |
| **Primary** | `#CD3F3E` | `#DA6F6F` | Primary actions (buttons, links, active states), brand accent |
| **Secondary** | `#1C2938` | `#47678D` | Secondary actions, navigation, supporting UI elements |
| **Text** | `#0F172A` | `#E0E2E5` | Body text, headings, labels |

### Token Application Guide

- **Primary (`#CD3F3E` / `#DA6F6F`)**: Submit buttons, active navigation items, links, focus rings, progress indicators. Use sparingly for emphasis.
- **Secondary (`#1C2938` / `#47678D`)**: Navigation bar background, secondary buttons, table headers, sidebar accents.
- **Surface (`#F1F5F9` / `#1C1E20`)**: Card backgrounds, form containers, dashboard panels, answer display area.
- **Background (`#FFFFFF` / `#121212`)**: Page-level background only.
- **Text (`#0F172A` / `#E0E2E5`)**: All readable content. Use opacity variants for muted/secondary text (e.g., `text/70` for descriptions).

### Status Colors (Both Modes)
Derive status indicator colors from the palette, supplemented with standard semantic colors:
- **Success**: Green — `Completed` status, successful upload, positive feedback
- **Error / Destructive**: Primary red tone — `Failed` status, validation errors, destructive actions
- **Warning**: Amber — partial responses, degradation alerts
- **Info**: Secondary blue tone — informational badges, pending states

All status colors must meet WCAG AA contrast on both Background and Surface tokens. Always pair color indicators with text labels.

### Dark Mode Implementation
- Dark mode is supported. Use a theme toggle (shadcn/ui `ThemeProvider` with `next-themes`).
- All components must respect the active theme via CSS variables — no hardcoded hex values in component code.
- shadcn/ui CSS variables in `globals.css` should map to the tokens above.

## Tone and Clarity Rules for UX Writing
- **Concise and direct**: No jargon in user-facing text. Use plain language.
- **Abstention messages**: Empathetic but clear — "We couldn't find an applicable policy. Please contact your HR department directly."
- **Error messages**: Actionable — tell the user what to do, not just what went wrong.
- **Admin messages**: Technical precision is acceptable; include specific status codes and reasons.
- **Citations**: Formal — use exact document name and section as recorded in metadata.
- **Bilingual readiness**: UI chrome in English; answer language matches the retrieved document language.

## Accessibility Requirements
- **Keyboard navigation**: All interactive elements (query input, buttons, forms, feedback) must be keyboard-accessible.
- **Screen reader support**: Proper ARIA labels on interactive elements; streamed answer content must be announced progressively.
- **Color contrast**: Status indicators (green/red/yellow) must meet WCAG AA contrast ratios; do not rely on color alone — use text labels alongside indicators.
- **Focus management**: After query submission, focus should move to the answer area; after form submission, focus moves to the status indicator.
- **Responsive design**: UI must function on desktop and tablet viewports. Mobile is not a Phase 1 requirement but layouts should not break on smaller screens.

## Assumptions
- **shadcn/ui** is the component library, built on Radix UI + Tailwind CSS. All standard UI elements should use shadcn/ui components.
- The design tokens above are the definitive color palette. Both light and dark modes are supported.
- No document preview/viewer is expected in Phase 1 — citations reference document name and page but do not link to the file.
- SignalR is a UX enhancement; the UI must be functional without it (manual refresh fallback).

## Open Questions
- **OQ-03:** Should the answer be rendered in the same language as the user's question (Filipino/English)?
- **OQ-05:** Are quality alerts displayed only in the dashboard, or should they also appear as toast/push notifications?

- Should the query interface maintain a visible query history/session list in a sidebar, or is each query standalone?
