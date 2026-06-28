# F-001 Slice 1: JWT Authentication Middleware & Basic RBAC

## Objective
Implement ASP.NET Core JWT authentication middleware to validate tokens from an external identity provider and enforce basic role-based access control (RBAC) across the API.

## Why this slice matters
Security is a foundational requirement. Before building document ingestion or query endpoints, the API must be able to securely identify callers, validate their tokens, and reject unauthorized requests. This establishes the secure boundary for all future features.

## In-scope behavior
- Configure JWT Bearer authentication in ASP.NET Core (.NET 8).
- Fetch and cache signing keys from the Identity Provider's JWKS endpoint.
- Validate token signature, expiration, and issuer.
- Extract `userId`, `role`, and `documentScope` claims from the JWT.
- Implement RBAC authorization policies for `Super Admin`, `HR Admin`, `Department Head`, and `Employee` roles.
- Return `401 Unauthorized` for missing/invalid/expired tokens.
- Return `403 Forbidden` for valid tokens lacking the required role for a given endpoint.
- Fallback to cached JWKS keys if the Identity Provider is temporarily unreachable.

## Out-of-scope behavior
- Identity Provider setup (assumed to be externally managed).
- User management, registration, or login UI (handled by the external provider).
- Applying `documentScope` to pgvector database queries (this will be addressed in Slice 2).
- Implementing specific business endpoints (e.g., upload or query) beyond basic test routes to verify auth policies.

## User or system outcome
The system securely rejects unauthenticated or unauthorized requests and provides a reliable mechanism for downstream controllers to access the authenticated user's ID, role, and scope.

## Architecture constraints
- Must run as middleware in ASP.NET Core (.NET 8).
- Must use an external JWKS for signature validation.
- Must not maintain its own user database or issue its own tokens.
- If JWKS fetch fails and cached keys expire, authenticated endpoints must return `503 Service Unavailable`.

## Data/security constraints
- All API endpoints (except health/readiness probes) must require a valid JWT.
- JWKS endpoint URL and required Issuer must be loaded from externalized configuration (environment variables).
- Tokens with expired signatures or insufficient roles must be strictly rejected.

## Acceptance criteria
- [ ] **AC-1:** Given a request without a JWT or with an invalid/expired JWT, the API returns `401 Unauthorized`.
- [ ] **AC-2:** Given a request with a valid JWT but insufficient role claims for a protected endpoint, the API returns `403 Forbidden`.
- [ ] **AC-3:** Given a request with a valid JWT and sufficient role claims, the API processes the request and the controller can successfully extract the `userId`, `role`, and `documentScope` claims.
- [ ] **AC-4:** Given the Identity Provider JWKS endpoint is unreachable, the system uses cached keys until the grace period expires, after which it returns `503 Service Unavailable` for auth-dependent endpoints.

## Dependencies
- External Identity Provider providing a JWKS endpoint.
- Configuration variables for Issuer and JWKS URL.

## Risks
- Misconfiguration of JWKS caching could lead to auth failures or acceptance of revoked keys.
- Claims mapping issues if the Identity Provider uses non-standard claim names for roles or scopes (Pending OQ-01 resolution).

## Assumptions
- The external identity provider schema and JWKS endpoint details will be provided via environment configuration.
- Roles are passed as a string array or single string in a known claim.

## Definition of success
Test endpoints configured with different role requirements correctly accept or reject HTTP requests based on the provided JWT claims. Integration tests can mock the JWKS endpoint to verify caching and validation behavior.
