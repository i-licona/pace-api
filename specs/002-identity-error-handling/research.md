# SPEC-002 research and decisions

**Date**: 2026-11-11. All design unknowns resolved; deployment issuer/audience/client redirect values remain operator inputs. Sources below were used as primary technical references; no package upgrades are applied by this document.

## R1 — Extend the existing boundary

**Decision**: Evolve SPEC-001 GlobalExceptionHandler and ProblemDetailsConfiguration rather than create parallel error middleware. All HTTP descriptors/writers and authentication plumbing remain in Api.
**Rationale**: Existing Program already calls AddProblemDetailsConfiguration, UseExceptionHandler and UseStatusCodePages. Current handler maps every exception to 500, lacks errorCode and has no unsupported-Accept fallback. Readiness currently has a 503 health body; the accepted clarification replaces it with centralized Problem Details while preserving healthy responses.
**Alternatives**: HTTP results in Application violates Clean Architecture; a second exception middleware duplicates response ownership.

## R2 — IProblemDetailsService with deterministic writer

**Decision**: Register a custom JSON IProblemDetailsWriter and a single responder around the standard service; the handler and nonexception adapters share it. Keep RFC 9457 semantics and RFC 7807-compatible fields.
**Rationale**: Default writer negotiation may decline incompatible Accept. A writer through the standard service preserves centralization and supplies stable JSON, no ad hoc serialization fallback. .NET 10 handled exceptions suppress diagnostics by default; explicitly log safe correlation once.
**Alternatives**: Results.Problem per endpoint bypasses response ownership; developer exception pages expose details; exception handler alone cannot catch ordinary statuses.
**Sources**: [ASP.NET error handling](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0), [API binding behavior](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0), [.NET 10 diagnostics](https://learn.microsoft.com/aspnet/core/breaking-changes/10/exception-handler-diagnostics-suppressed?view=aspnetcore-10.0).

## R3 — Preserve scheme behavior before writing

**Decision**: Authorization result handler delegates to default Challenge/Forbid then writes; JWT events annotate only. Status pages normalize direct challenges and bodyless statuses.
**Rationale**: Bearer OnChallenge precedes setting WWW-Authenticate; early body writes can start the response before headers. Explicit handling for 405/429 preserves Allow/Retry-After.
**Alternatives**: HandleResponse plus rebuilding challenges increases protocol risk; catch UnauthorizedAccessException cannot cover framework authorization decisions.
**Sources**: [Authorization middleware response](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/customizingauthorizationmiddlewareresponse?view=aspnetcore-10.0), [JwtBearerHandler implementation](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Security/Authentication/JwtBearer/src/JwtBearerHandler.cs), [Rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0).

## R4 — Async application validation, explicit results

**Decision**: FluentValidation ValidateAsync in command handler; transport-free typed failures; Api maps to Problem Details. RouteHandlerOptions.ThrowOnBadRequest explicit across environments.
**Rationale**: Async use cases and Minimal APIs do not use MVC's synchronous automatic-validation pipeline. Expected invalid data is an application outcome, distinct from unexpected exceptions.
**Alternatives**: FluentValidation.AspNetCore automatic validation is inappropriate for Minimal APIs; DataAnnotations would duplicate the chosen validation mechanism.
**Sources**: [FluentValidation ASP.NET integration](https://docs.fluentvalidation.net/en/latest/aspnet.html), [Async validation](https://docs.fluentvalidation.net/en/latest/async.html).

## R5 — Configurable external OIDC / Keycloak reference

**Decision**: JWT Bearer standard discovery/JWKS, reference Keycloak realm with native public Flutter client and Authorization Code + S256 PKCE. Backend stores only local identity association, never credentials/tokens.
**Rationale**: Meets constitution without custom auth server; generic configuration permits other providers with an explicit claim/token profile.
**Alternatives**: Auth0/Entra are possible provider substitutions but unnecessary platform commitments here; custom passwords/token issuance conflicts with delegated identity intent. No live provider dependency in CI.
**Sources**: [JWT validation](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0), [Keycloak discovery](https://www.keycloak.org/securing-apps/oidc-layers), [Native OAuth](https://www.rfc-editor.org/rfc/rfc8252).

## R6 — Explicit atomic registration and minimal persistence

**Decision**: Existing PostgreSQL/EF context stores User plus ExternalIdentity unique on issuer+subject. POST register is convergent (200); GET current user never writes. Unique-conflict recovery rolls back and rereads using a clean context.
**Rationale**: Read-only query semantics and retry safety for mobile clients; unique constraint prevents duplicate identity/orphan account races. Subject alone or email is unsafe for identity matching.
**Alternatives**: Just-in-time writes inside authentication/GET violate query semantics; ASP.NET Identity password tables add unused credential ownership; generic repositories and separate identity database add no value.

## R7 — Preserve foundation operational contracts

**Decision**: Keep health/system successful payloads unchanged. Per the accepted 2026-11-11 clarification, return centralized Problem Details for readiness 503 with traceId and errorCode service_unavailable, updating its endpoint and regression tests. No changes to solution/reference graph, baseline migrations or production code during planning.
**Rationale**: The user approved this specific SPEC-001 contract change to align readiness failures with constitutional principle XVI; the probe route, anonymous access and status semantics remain intact.
**Alternatives**: Preserving the old readiness 503 body would require an explicit constitutional exception; the user selected the shared contract instead. Rewriting already-started bodies remains prohibited; the readiness endpoint must select the central responder before writing.

## Standards and persistence references

[RFC 9457, superseding RFC 7807](https://www.rfc-editor.org/rfc/rfc9457), [Bearer challenge semantics RFC 6750](https://www.rfc-editor.org/rfc/rfc6750), [PKCE RFC 7636](https://www.rfc-editor.org/rfc/rfc7636), [PostgreSQL deterministic collations](https://www.postgresql.org/docs/18/collation.html).


## R8 — Detailed design review: lifetimes, authorization and failed writers

**Decision**: Keep scoped stores/current actor out of singleton handlers; define response ownership Unclaimed/Writing/Completed/Failed; abort on failed centralized serialization without invoking framework fallback; evaluate scopes only in authorization. Define READ COMMITTED registration transaction with one SaveChangesAsync and no implicit retry execution strategy.
**Rationale**: These details prevent captured DbContexts, duplicate JSON writes, incorrect 401 scope responses and replay of partial transaction work. Separate operation-local contexts make unique-conflict recovery explicit. The EF Infrastructure design-time factory remains the migration startup project, independent of OIDC runtime configuration.
**Alternatives considered**: Scope rejection in token validation confuses 401/403; a second serializer after service failure breaks the single-writer guarantee. A single SaveChanges implicit transaction would also be atomic, but the retained explicit transaction makes the existing documented rollback/commit/recovery boundary unambiguous; do not layer implicit execution-strategy retries over it.
**Sources**: [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions), [JWT Bearer configuration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0), [ASP.NET error handling](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling?view=aspnetcore-10.0).

## R9 — Architectural decision records

**Decision**: Add proposed ADR-0002 (centralized error contract) and ADR-0003 (external OIDC with local identity). Do not mark them Accepted in a planning command.
**Rationale**: Constitution XIV requires explicit decision records for authentication/persistence and material public-contract changes. research.md alone does not provide the repository ADR lifecycle.
**Alternatives considered**: Treating the implementation plan as an accepted ADR hides the review status. Editing the constitution is unnecessary: the readiness clarification now conforms to its unified error contract.
