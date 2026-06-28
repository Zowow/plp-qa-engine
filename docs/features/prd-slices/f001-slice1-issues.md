# F-001 Slice 1: Implementation Issues

This document breaks down **F-001 Slice 1: JWT Authentication Middleware & Basic RBAC** into thin, vertical implementation issues.

## 1. Configure JWT Bearer Authentication and JWKS Integration
* **Objective:** Establish the foundational ASP.NET Core middleware to validate tokens using an external JWKS endpoint.
* **Why it matters:** This proves the application can securely communicate with the external identity provider and reject unauthenticated requests. This establishes the secure boundary for all future features.
* **Scope:**
  * Configure JWT Bearer Auth in `LaborPolicy.Api/Program.cs`.
  * Fetch and cache signing keys from the external JWKS URL.
  * Validate token signature, issuer, and expiration.
  * Set up a basic unauthenticated `/health` endpoint.
  * Set up a basic authenticated test endpoint (`/api/test/auth`).
* **Touched layers:** API (`Program.cs`, Middleware, Test Controller)
* **Constraints:** Must load JWKS URL and Issuer from environment variables. No hardcoded secrets. Must use ASP.NET Core built-in JWT middleware.
* **Acceptance checks:**
  * [ ] `GET /health` without a JWT returns `200 OK`.
  * [ ] `GET /api/test/auth` without a JWT returns `401 Unauthorized`.
  * [ ] `GET /api/test/auth` with an expired or invalid JWT returns `401 Unauthorized`.
  * [ ] `GET /api/test/auth` with a valid JWT returns `200 OK`.
* **Dependencies:** Configuration variables for Issuer and JWKS URL. (May require a mock JWT issuer for local development).
* **Implementation mode:** Foundation

## 2. Implement Role-Based Access Control (RBAC) Policies
* **Objective:** Extract specific business claims and enforce endpoint-level access control based on roles.
* **Why it matters:** Ensures that authenticated users can only access endpoints authorized for their role (e.g., HR Admin vs. Employee), which is a core security requirement.
* **Scope:**
  * Map incoming JWT claims to standard domain claims (`userId`, `role`, `documentScopeIds`).
  * Define ASP.NET Core authorization policies (`RequireHRAdminOrSuperAdmin`, `RequireDepartmentHead`, `AllowAllAuthenticated`).
  * Apply these policies to test controller endpoints to verify access control.
  * Ensure `403 Forbidden` is returned for valid tokens lacking the required role.
* **Touched layers:** API (`Program.cs`, Auth Policies, Test Controller)
* **Constraints:** Roles should be parsed from a known claim (either as string array or single string).
* **Acceptance checks:**
  * [ ] `GET /api/test/admin` with an Employee JWT returns `403 Forbidden`.
  * [ ] `GET /api/test/admin` with an HR Admin JWT returns `200 OK`.
  * [ ] Controller can successfully extract `userId`, `role`, and `documentScope` claims from the `HttpContext.User`.
* **Dependencies:** Issue 1 (JWT Auth Middleware).
* **Implementation mode:** Core logic

## 3. Implement JWKS Fallback and 503 Graceful Degradation
* **Objective:** Handle scenarios where the external Identity Provider's JWKS endpoint is temporarily unreachable.
* **Why it matters:** Ensures the API remains robust against upstream identity provider outages while maintaining strict security constraints.
* **Scope:**
  * Configure JWKS caching with a defined grace period.
  * Implement middleware or configuration to return `503 Service Unavailable` for auth-dependent endpoints when the JWKS fetch fails and cached keys have expired.
  * Write integration tests (mocking the JWKS endpoint) to verify caching and 503 behavior.
* **Touched layers:** API (Middleware, Auth Configuration), Tests.
* **Constraints:** Must not accept tokens if signatures cannot be validated against non-expired, trusted keys. If the fallback keys expire, the system must fail closed (503).
* **Acceptance checks:**
  * [ ] If JWKS is unreachable, the system successfully validates tokens using cached keys within the grace period.
  * [ ] If JWKS is unreachable and cached keys expire, the system returns `503 Service Unavailable` for authenticated endpoints.
* **Dependencies:** Issue 1 & 2.
* **Implementation mode:** Hardening & Testing

---

## Flags & Notes
* **Ambiguity Flag:** The exact identity provider is not yet specified (`OQ-01`). For local testing, we will need to set up a mock JWT issuer (e.g., using `dotnet user-jwts` or a local stub) to generate tokens that the API can validate.
* **Ordering Rationale:** Issue 1 establishes the connection to the Identity Provider. Issue 2 adds the business-specific authorization rules. Issue 3 hardens the system against failure. This ordering allows for early validation of the core authentication flow before addressing edge cases.
