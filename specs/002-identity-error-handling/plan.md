# Implementation Plan: SPEC-002 — Identity and Centralized Errors

**Branch**: Not created (setup script reports a feature-derived fallback, not a verified Git branch).
**Date**: 2026-11-11 | **Spec**: [spec.md](spec.md)
**Input**: SPEC-002 requirements and the user's fifteen mandatory technical decisions.

## Summary

Extend SPEC-001 in place. First establish a single error catalog and response-writing path in Pace.Api, then explicit application validation/results, then configurable JWT Bearer authentication and a minimal identity registration/read slice. Preserve all four production projects, project-reference edges, PostGIS baseline, observability, CI and successful health/system contracts; the approved readiness 503 body changes to Problem Details. No production code is implemented in this phase.

## Technical Context

**Language/Version**: C# / existing .NET 10 target and SDK policy.
**Primary Dependencies**: Existing ASP.NET Core Minimal APIs, FluentValidation 12.2.0, EF Core 10.0.14 / Npgsql 10.0.3 as currently pinned. Add Microsoft.AspNetCore.Authentication.JwtBearer matching the existing ASP.NET Core patch in Directory.Packages.props; verify compatible maintained patch during implementation rather than broadly upgrading packages. No mediator, MVC controllers, AutoMapper or generic repository.
**Storage**: Existing PostgreSQL 18/PostGIS 3.6 through PaceDbContext; new identity schema/migration only.
**Testing**: Existing xUnit v3, WebApplicationFactory, Testcontainers.PostgreSql and NetArchTest. Real JWT Bearer processing with locally signed test tokens and a deterministic discovery/JWKS server; no fake authentication scheme for authentication acceptance cases.
**Target Platform**: Existing Linux Docker service; Flutter native clients consume external OIDC and API contracts.
**Project Type**: API service; no new production project.
**Performance Goals**: No external user-info request per API call; JWT validation uses cached discovery/JWKS. Measure baseline versus normalization overhead in tests; no invented throughput SLA.
**Constraints**: One response owner; no raw production details; Application/Domain have no HTTP or ProblemDetails dependencies; controlled migrations; no persisted tokens or credentials.
**Scale/Scope**: Single configured trusted issuer and audience per deployment; local registration and current-user lookup only. Multiple issuer support and cross-provider account linking are deferred.

## Constitution Check

Pre-research: layer, scope and clarified-contract gates PASS. Post-design: technical design gates PASS; proposed ADR acceptance, implementation tests and production release conditions remain explicit future gates, not completed validations.

| Principle | Design evidence / future enforcement |
| --- | --- |
| I: dependency direction | Same four projects and exact edges; HTTP mapping, JWT integration and Problem Details live in Api; typed application ports implemented by Infrastructure. Architecture tests forbid HTTP types in inner layers. |
| II–III: domain and use cases | User aggregate with activation invariant; RegisterIdentity command and GetCurrentIdentity query; explicit Result and concrete identity persistence port; async validators in Application. |
| IV: simplicity | No custom password service, mediator, generic repository, additional unit of work or new hosting platform. |
| V: persistence | EF Fluent API, PostgreSQL constraints, UTC, explicit migration deployment. |
| VI: API/errors | Minimal APIs /api/v1; RFC 9457 contract remains RFC 7807-compatible; transport mapping exclusively in Api. |
| VIII: security | Trusted OIDC issuer, audience/signature/lifetime checks, permissions distinct from authentication; no secrets/tokens in DB/logs. |
| XIV: recorded decisions | Proposed ADR-0002 and ADR-0003 record the central error boundary, external authentication and identity persistence. Acceptance is an implementation gate, not implied by document generation. |
| XVI: unified error handling | Exception, validation, auth, status and readiness failures share the same responder/service; no health-error exemption. |
| X–XI: operations/tests | Existing telemetry retained; all required errors have real-pipeline integration cases, real PostgreSQL identity tests and architecture gates. |

RFC 9457 supersedes RFC 7807. Use the common Problem Details wire fields and additive extensions to satisfy the request without weakening the constitution. The 2026-11-11 clarification explicitly replaces SPEC-001's `/health/ready` unhealthy JSON body with a 503 Problem Details document (errorCode service_unavailable). Keep its route, anonymous access and healthy 200 payload unchanged. Update HealthEndpoints to invoke the central responder before writing any unhealthy body; do not rely on status pages to rewrite an existing body.

## Project Structure

### Documentation (this feature)

spec.md, plan.md, research.md, data-model.md, sequences.md, testing-strategy.md, quickstart.md, tasks.md, contracts/openapi.yaml, contracts/error-catalog.md, contracts/oidc-flutter.md and checklists/requirements.md.

### Source Code (repository root; planned changes only)

- `src/Pace.Api/ErrorHandling/`: evolve GlobalExceptionHandler.cs and ProblemDetailsConfiguration.cs; add ErrorCatalog.cs, ApiProblemResponder.cs, ApplicationResultMapper.cs, StatusCodeProblemDetails.cs and ApiProblemDetailsWriter.cs.
- `src/Pace.Api/Authentication/`: JwtBearerConfiguration.cs, BearerProblemDetailsEvents.cs, ProblemDetailsAuthorizationResultHandler.cs and CurrentActor.cs.
- `src/Pace.Api/Endpoints/IdentityEndpoints.cs`; request/response contracts in `src/Pace.Api/Contracts/Identity/`; `src/Pace.Api/RateLimiting/RateLimitingConfiguration.cs`.
- `src/Pace.Application/Common/`: transport-free Result.cs, ApplicationError.cs, ErrorKind.cs and ValidationFailure.cs.
- `src/Pace.Application/Identity/RegisterIdentity/` and `GetCurrentIdentity/`: command/query, handlers, validator; `Identity/IIdentityStore.cs` and `ICurrentActor.cs`.
- `src/Pace.Domain/Identity/`: User.cs and ExternalIdentity.cs; only invariants required here.
- `src/Pace.Infrastructure/Identity/EfIdentityStore.cs`; `Persistence/Configurations/` and a new migration in existing `Persistence/Migrations/`.
- Extend all three existing test projects; fault injection endpoints only in test-host fixtures.

## Centralized error design (first implementation milestone)

### Ownership and registration

`AddProblemDetails` registers IProblemDetailsService. `AddExceptionHandler<GlobalExceptionHandler>()` registers the existing evolved IExceptionHandler. All error-producing adapters delegate to ApiProblemResponder, which selects an immutable catalog descriptor and calls IProblemDetailsService. Only the registered IProblemDetailsWriter serializes ProblemDetails; no endpoint-specific Results.Problem, Results.ValidationProblem, JSON error serializer or catch-and-write middleware.

Register ApiProblemDetailsWriter before AddProblemDetails; its CanWrite accepts API error responses even for unsupported Accept values, and emits application/problem+json with System.Text.Json. This explicit error-content policy avoids the default writer returning false for text/html or application/xml. The writer must invoke the configured CustomizeProblemDetails callback (or apply the same catalog/extension enrichment before serialization); tests enforce consistent enrichment. TryWriteAsync false before writing is a configuration/test failure: mark response ownership failed, emit one sanitized writer-failure event and abort the request without attempting another serialization. It is not a successfully handled response. There is no fallback plaintext or HTML body.

ApiProblemResponder checks Response.HasStarted and a per-request ownership marker before attempting a write. It sets the status, safe metadata and errorCode/traceId and invokes the service once. Set the marker immediately before writing; if the writer throws, propagate and log without retrying serialization. For HEAD return identical status/headers without a body; do not add bodies to 1xx, 204, 304, completed/started responses or aborted requests. Existing nonempty error bodies are not replaced. New business endpoints must use this path; arbitrary third-party written bodies cannot be normalized after the fact.

Use HttpContext.TraceIdentifier for traceId, preserving SPEC-001 correlation; log OpenTelemetry Activity trace/span separately. Instance is Request.Path only, never query strings. Problem titles/details/messages are allowlisted English text; clients branch on stable errorCode, not text. Error cache policy: Cache-Control: no-store for generated problems. Preserve WWW-Authenticate, Allow, Retry-After, CORS, correlation and applicable transport headers. Do not call Response.Clear in response adapters.

### Pipeline

Composition order: request correlation scope → UseExceptionHandler → UseStatusCodePages(custom callback) → UseRouting → UseAuthentication → UseRateLimiter → UseAuthorization → mapped endpoints. Explicit routing is required for endpoint limiter metadata. Authentication precedes user-partitioned rate limiting; limiting precedes endpoint authorization. Health/system endpoints AllowAnonymous; health bypasses limiter. Register authentication/authorization services explicitly.

Set RouteHandlerOptions.ThrowOnBadRequest=true in all environments so Minimal API binding failures reach the exception mapper consistently. Do not register ASP.NET automatic validation alongside FluentValidation. No developer exception page for API error responses in Development or Production.

### Exception and result mapping

See [error catalog](contracts/error-catalog.md) for the exhaustive initial table. Expected validation, not-found, conflict and forbidden outcomes use Result<T>/ApplicationError, not exceptions. API result mapper resolves ErrorKind to an allowlisted descriptor. Unknown application codes/kinds fail closed to internal_error, never publish arbitrary messages. Scoped Application handlers are not injected into singleton IExceptionHandler; it depends only on stateless mappers, logger and IProblemDetailsService.

GlobalExceptionHandler handles unexpected exceptions, known application/domain exception types and BadHttpRequestException statuses. Domain exceptions contain no HTTP metadata. Infrastructure translates only known identity-constraint/concurrency failures into application results; never map every DbUpdateException or ArgumentException to a client error. Cancellation with RequestAborted means no write and no synthetic HTTP 499 contract; unexpected cancellation is 500. Once streaming has started, middleware cannot replace status/body: log once and let the server terminate the response.

Configure .NET 10 handled-exception diagnostics deliberately: the global handler emits one structured error event for unexpected faults; keep framework suppression for handled exceptions to avoid duplicates. Log type, error code and correlation only, not raw exception messages, tokens or request bodies. Do not attach the exception object to production logs. Observability assertions cover both logs and tracing attributes to prevent accidental detail capture.

### Status, authentication and authorization paths

- UseStatusCodePages handles bodyless 400–599 emitted by routing/framework/endpoints, including 404, 405, 413, 415 and ordinary 503. It maps the actual status via the same catalog; retains status and existing headers. Never redirect or re-execute requests for errors.
- JwtBearer OnChallenge sets the intended code in request state, retaining the default Bearer challenge generation with IncludeErrorDetails=false; it does not HandleResponse or write a body. JwtBearer OnForbidden records access_denied without writing. OnAuthenticationFailed records only sanitized classification; invalid tokens are still challenged, not converted into exceptions/500.
- A custom IAuthorizationMiddlewareResultHandler delegates to the default AuthorizationMiddlewareResultHandler so ChallengeAsync/ForbidAsync and relevant headers execute first, then writes through ApiProblemResponder if the response is still unwritten. It owns authorization-short-circuit bodies. Direct Challenge/Forbid outside authorization are caught by status-code pages after the Bearer handler returns. Explicit application denials call ForbidAsync before the centralized writer. Status pages observe an existing body and do nothing.
- DefaultAuthenticateScheme/DefaultChallengeScheme are Bearer. No cookie redirects; missing/invalid tokens yield 401, valid tokens lacking required scopes yield 403. Where a scope policy identifies required scopes, preserve/add an RFC 6750 Bearer insufficient_scope challenge on 403; never include raw token-validation messages. Do not invent insufficient_scope for disabled accounts.
- Configure AddRateLimiter with rejection status 429 and OnRejected using the same responder. Retain Retry-After when lease metadata supplies it (round positive seconds up); no invented retry time otherwise. Fixed window per authenticated issuer+subject or anonymous client IP, queue length zero; defaults 60/minute for registration and 120/minute for current identity, configurable. Limits are per instance and not a distributed abuse-control guarantee. Only trust forwarded IP from explicitly configured proxies.

## Validation design

Application RegisterIdentityValidator uses FluentValidation ValidateAsync(command, cancellationToken) inside the handler before persistence. Register validators via existing Application DI. Failure list is transport-free and contains client field name, allowlisted message and stable rule code; no attempted values or FluentValidation metadata. Normalize to errors: map<string,string[]> plus validationErrors: array of {field,code,message}. JSON names use displayName, not CLR property names. Multiple failures are grouped and deduplicated deterministically. Null command/body and binding failures are separate invalid_request outcomes; domain invariants remain enforced in Domain.

## Authentication, identity and dependencies

Keycloak is the reference external OIDC provider; do not add a provider SDK or implement password grants. JwtBearer uses configured Authority, Audience and standard discovery/JWKS; RequireHttpsMetadata=true except explicitly local test configuration. Validate issuer, audience, signature, exp and nbf with 60-second clock skew and RS256 allowlist initially; authenticate only user access tokens with nonempty iss/sub; evaluate required scopes exclusively in authorization policies, so missing permissions on an otherwise valid token produce 403 rather than 401. Restrict azp/client_id to a configurable allowed public-client list (pace-flutter reference); disable service accounts and token exchange into that client. A subject claim alone is not a user-only guarantee. MapInboundClaims=false; normalize space-delimited scope and provider scp arrays through a documented claims adapter. Required audiences/scopes must be issued by the provider; ID tokens and app-only credentials are not API user credentials. Configure a provider-specific access-token marker check (Keycloak payload typ=Bearer) in addition to audience validation, replaceable for another provider; never rely on the JOSE JWT typ header alone.

Configuration: Authentication:Oidc:{Authority,Audience,RequireHttpsMetadata,AllowedAlgorithms,ClockSkewSeconds,AccessTokenProfile,AllowedClientIds}, plus configurable permission names pace.identity.register and pace.identity.read. Validate options at startup; never silently disable authentication if missing. Existing anonymous endpoints still work with valid configuration and no token. Discovery/key refresh uses standard JwtBearer configuration manager; test key rotation and unknown key behavior. Known cached keys may continue to validate during provider outages; inability to establish trust fails closed as 401 with sanitized response, never bypasses validation. Outage details go only to safe operational telemetry. No per-request introspection/userinfo call.

Identity registration is explicit POST /api/v1/identity/registrations; it creates a local user on the first valid request and returns 200 for both first creation and retries. Existing registration ignores a changed valid displayName; it is not a profile update. GET /api/v1/identity/me reads only and yields 409 identity_registration_required if no local association exists. Both require their named scopes. Disabled local user yields 403 identity_disabled. Claims are supplied via Application ICurrentActor implemented in Api; commands do not accept client-supplied issuer/subject/userId. IIdentityStore exposes register-or-get and lookup operations, implemented with the existing DbContext in Infrastructure.

Dependency delta: JWT Bearer package in Api only; all other required libraries already exist. Domain adds concrete identity concepts without framework imports. Application adds result/validator/use-case contracts, not HTTP statuses. Infrastructure owns transaction/retry/constraint translation. No existing project-reference edge changes. Flutter and provider registration are external configuration dependencies, not new backend projects.

## Delivery and compatibility

US1 error normalization → US2 validation → US3 identity/auth integration → full regression gate. US1 and US2 are verified with test-only routes before production identity endpoints exist. Keep SPEC-001 successful payloads, anonymous health/system access, OpenAPI Development-only policy and existing migration intact. New migration explicitly applied before enabling identity endpoints; never run on API startup. Rollback application first while leaving additive identity schema in place; destructive down migrations require a separate operational decision. New errorCode is additive. Apply the approved readiness 503 contract change described above and update its regression assertions; successful readiness remains unchanged.

## Complexity Tracking

No constitutional violations. A catalog, responder and custom writer serve distinct purposes: deterministic mapping, single ownership and stable serialization/content negotiation. The custom authorization result handler exists specifically to preserve scheme semantics for non-exception failures. No generic platform abstractions beyond these required boundaries.

## Design outputs and acceptance gates

See [research](research.md), [database model](data-model.md), [sequences](sequences.md), [contracts](contracts/openapi.yaml), [Flutter integration](contracts/oidc-flutter.md), [testing](testing-strategy.md), [quickstart](quickstart.md) and [tasks](tasks.md). All fifteen mandatory decisions are traced in testing-strategy.md. No unresolved design clarification remains; deployment values such as real authority, audience and redirect URIs are configuration inputs, not placeholders in the design.


## Detailed component contracts and lifetimes

These are design interfaces, not implemented signatures. Keep HTTP adapters in Api and inject scoped collaborators at request execution rather than into singleton exception/auth middleware handlers.

| Component | Lifetime / inputs | Output and boundaries |
| --- | --- | --- |
| ErrorCatalog | Singleton, immutable descriptors keyed by allowlisted errorCode/known exception kind | Safe type/title/detail/status; never reads exception.Message or arbitrary error text |
| ApiProblemResponder | Singleton/stateless, HttpContext + descriptor + sanitized optional field failures | Response ownership outcome; sets status/headers and uses IProblemDetailsService; request state only in HttpContext.Items |
| ApiProblemDetailsWriter | Singleton, ProblemDetailsContext; uses configured serializer/options only | One application/problem+json document, or HEAD headers with no bytes; no persistence/authentication/exception mapping |
| GlobalExceptionHandler | Framework singleton, exception + current context | Known mapping or internal_error; true only for completed/owned body or legitimate bodyless outcome; no DI scope capture |
| ApplicationResultMapper | Stateless Api adapter, Result<T> + response mapper + current context | Successful typed transport result, otherwise delegates to central responder; calls scheme ForbidAsync for Forbidden first |
| ProblemDetailsAuthorizationResultHandler | Singleton, policy result + next middleware | Delegates challenge/forbid to default handler before normalization; success runs next once |
| Bearer events | Per-request callbacks, sanitized failure classification | Annotates context only; framework retains token/challenge behavior; no body writes |
| CurrentActor | Scoped, IHttpContextAccessor or current request adapter | Validated external identity snapshot; no raw token exposure |
| RegisterIdentity/GetCurrentIdentity handlers | Scoped, ICurrentActor + validator/store as applicable | Result<IdentityDto>; no IResult/ProblemDetails/status integers |
| EfIdentityStore | Scoped, context factory producing operation-local PaceDbContext | Register-or-get and lookup projections; owns transaction rollback and clean-context recovery |
| RegisterIdentityValidator | Scoped through existing Application DI | Async transport-free validation failures; no database write and no HTTP context |

Use AddDbContextFactory<PaceDbContext> for identity operation/recovery contexts while retaining scoped PaceDbContext resolution for the existing readiness probe. Use the same provider, connection and PostGIS options for factory and scoped contexts; configure options lifetimes compatibly and verify DI validation with ValidateScopes/ValidateOnBuild. Do not register conflicting independent provider configurations. No new persistence abstraction is introduced solely for retries.

### Response ownership state machine

Per-request states: Unclaimed → Writing → Completed; Writing → Failed on serialization/transport failure; Unclaimed → Suppressed for HEAD/body-prohibited/aborted cases. The state is internal Api metadata, never part of the public contract.

1. Reject attempts after Completed/Writing/Failed, existing body or Response.HasStarted. Never clear an already-written response. A guard skip is not proof that the caller handled a new exception.
2. Confirm requested status is 400–599 and request is not aborted. Select safe catalog metadata and extensions before claiming the write. HEAD uses normal error status/headers, marks completion and emits zero body bytes; never set a nonzero Content-Length for an omitted body.
3. Claim Writing immediately before calling IProblemDetailsService.TryWriteAsync. The custom writer handles all supported API error contexts regardless of Accept. It applies the configured customization once, then serializes once.
4. Success becomes Completed. A false return or writer exception becomes Failed. Log a sanitized classification and call HttpContext.Abort; propagate writer exceptions as appropriate, but never return to the service or another writer for a fallback response. The outer exception boundary checks Failed before attempting to map a new exception. Integration tests require one writer invocation, not a successful problem document on a broken transport.
5. IExceptionHandler returns true for successful owned output (including valid HEAD handling); for failed/aborted output, terminate through the abort path without claiming a completed problem response. After started-stream exceptions, let the server terminate; no 500 replacement guarantee exists.

Do not use a global lock: middleware execution within a request is sequential. Background or parallel tasks may not write the same HttpResponse; enforce that rule at endpoint boundaries. The custom writer is the only serializer, but mapping/suppression stays in the responder so transport policy is not scattered across writers.

### Request decision precedence

The effective order is authentication trust validation → endpoint limiter → scope authorization → Minimal API binding → application validation → domain rules and local-account state → persistence. Tests should isolate a single fault unless explicitly testing precedence. Therefore an anonymous malformed request to a protected endpoint is 401, a trusted token lacking required scope is 403 even if its body is invalid, and a valid authorized request exceeding its quota is 429 before validation. For registration with a valid token/scope but invalid displayName and an already-disabled local association, validation runs first and returns 400; a valid registration/read against that association returns 403 identity_disabled. This avoids an undocumented DB lookup ahead of validation and does not create side effects. Unknown routes are not protected by a fallback authorization policy in this feature: they remain routing 404, and method failures remain 405. Require named scopes explicitly on both identity endpoints.

### Pipeline and registration verification

- Register writer, AddProblemDetails, catalog/responder and AddExceptionHandler; register FluentValidation/handlers, EF factory/store, authentication/authorization and limiter options. Validate all configuration and scope lifetimes before serving traffic.
- Ensure the custom writer is selected before the framework default and customization executes once. Test the resolved writer selection with incompatible Accept and the actual service, not just a directly instantiated writer.
- Keep correlation outside exception handling so the final safe fault event remains in scope. UseStatusCodePages surrounds downstream routing/auth/limiter work. API exceptions are never routed to HTML developer error pages.
- Native Flutter requires no browser CORS policy. If an existing or future web client needs CORS, place configured CORS after routing and before auth/limiting; preserve its headers and do not invent wildcard credentialed CORS.
- Anonymous health/system routes explicitly AllowAnonymous. JWT validation is lazy with cached discovery; missing/invalid startup configuration fails startup, while provider downtime does not make liveness depend on the provider. Readiness remains a database-connectivity probe; it is not a live provider reachability probe.

## Phase 0 — Research decisions and dependency evaluation

Research is consolidated in research.md; no unresolved technical clarification marker remains. Compare the current source with the planned boundary before implementation, including existing ProblemDetails tests, EF design-time factory and the original migration. Reuse current package versions; evaluate the added JWT Bearer package for compatibility, maintained/security status and direct Api-only reference before restore. Do not add Keycloak adapters or a mobile SDK to this backend repository.

| Dependency | Why required | Decision / validation |
| --- | --- | --- |
| ASP.NET Core diagnostics, Problem Details and authorization | Standard handler/service/status/scheme infrastructure | Shared framework, already present; extend instead of replace |
| JWT Bearer package | External access-token validation and challenges | Only new direct production package; central compatible patch pin and signed-JWT integration tests |
| FluentValidation | Async application-boundary validation | Existing package/DI; no MVC auto-validation package |
| EF Core / Npgsql / NetTopologySuite | Identity persistence alongside baseline PostGIS | Reuse existing stack; real PostgreSQL tests and reviewed additive migration |
| Keycloak | Reference trust/profile configuration for external issuer | External deployment dependency, no backend SDK/container added by planning |
| Native OIDC SDK | Flutter browser/PKCE behavior | Mobile-repository responsibility; backend specifies protocol contract only |

Proposed ADRs: [ADR-0002](../../docs/adr/0002-centralized-problem-details.md) and [ADR-0003](../../docs/adr/0003-external-oidc-local-identity.md). Mandatory user technical decisions and the readiness clarification are already inputs; ADR Proposed status records that implementation review has not yet occurred, not a request to repeat authorization for documentation work.

## Phase 1 — Design deliverables and delivery checkpoints

| Checkpoint | Concrete output | Dependency | Acceptance before proceeding |
| --- | --- | --- | --- |
| D0: design baseline | Spec/clarification, catalog, contracts and proposed ADRs | SPEC-001 and constitution | No contradictory readiness contract; all required mappings identified |
| D1: central errors | Catalog, responder, writer, evolved exception handler, status pages and unhealthy readiness adapter | D0, test-only fault host | E01/E05–E09/E12/E15/E17–E21 pass without identity endpoints; all writers use central service |
| D2: validation | Async validator, transport-free results/failures, deterministic client field mapping | D1 | E02–E04 and I05; invalid input performs zero writes |
| D3: trust and auth | OIDC options, JWT validation, scope policies, default-handler delegation, limiter | D1, deterministic discovery/JWKS fixture | E10–E14/E22; challenge headers preserved; no fake authentication scheme |
| D4: local identity | Domain mappings, reviewed migration, atomic store, registration/read handlers and endpoint contracts | D2/D3, PostgreSQL fixture | I01–I07/E16; twenty request race converges; GET does not create users |
| D5: verification | Full suites, API contract comparison, provider smoke test and deployment instructions | D1–D4 | All E01–E22/I01–I07, architecture gates and changed readiness baseline pass |

D1 is the first useful delivery slice, not completion of SPEC-002. The existing tasks.md remains the Phase 2 work breakdown; this command details design and does not regenerate or execute tasks. Any later task regeneration must incorporate the component lifetimes, ownership state machine and precedence defined here.

## Deployment and compatibility details

1. Configure the external realm/public client and API audience/scopes; supply validated settings through secure environment/deployment configuration. Do not commit a real authority secret or user token. Require client allowlist, access-token profile and HTTPS metadata in production.
2. Build the candidate, review migration SQL against the SPEC-001 baseline, back up shared identity data according to deployment policy and apply the additive identity migration explicitly. EF tooling uses Pace.Infrastructure as both project and startup-project via the existing design-time factory; it must not need live OIDC configuration to construct the model.
3. Deploy API binaries after schema/configuration readiness. Validate anonymous liveness, healthy readiness and public system payloads. Verify the unhealthy readiness 503 media type/body change with monitoring consumers; status-only probes continue using 503 semantics.
4. Roll back application binaries if needed while retaining additive identity tables. Rolling back binaries also restores the previous readiness error body; deployment notes must identify this consumer-visible difference. Never automatically drop identity data.
5. Before a production release (outside this planning task), supply environment-specific TLS/encryption, retention/deletion policy, backup/recovery and capacity/availability objectives. They are release gates, not invented measured guarantees in this plan.

## Post-design constitution review

Layering, errors (VI/XVI), validation, identity security, migration ownership and test design comply by design. Proposed ADRs supply the required architectural decision records; their review/acceptance is pending before implementation completion. No constitution edit or exemption is needed for readiness after the accepted clarification. Personal-data lifecycle policy and production operations remain explicit release prerequisites. No production code, schema, running service or external identity account has changed in this planning run.


### Registration transaction implementation constraint

Keep the existing explicit transaction decision: use BeginTransactionAsync with READ COMMITTED, attach User and ExternalIdentity, perform a single SaveChangesAsync, then CommitAsync. Do not enable EnableRetryOnFailure for this operation or combine it with an implicit retry execution strategy. On the named unique-constraint failure, dispose/rollback the entire transaction and context before one clean-context lookup. A successful commit followed by a lost response is recovered by the next explicit registration request, not by replaying a partially completed transaction. If an execution strategy is introduced later, redesign and test the entire transaction as a retry unit before enabling it.

### Configuration validation contract

| Setting | Required / rule |
| --- | --- |
| Authority | Required absolute HTTPS issuer URI in production; must exactly match discovery/token issuer |
| Audience | Required nonblank API resource audience; not the Flutter client id |
| RequireHttpsMetadata | true in production; false allowed only through explicit local/test override |
| AllowedAlgorithms | Nonempty allowlist, RS256 reference; no symmetric secret or none algorithm |
| ClockSkewSeconds | 0–120 inclusive; default 60 |
| AccessTokenProfile | Required supported profile; KeycloakBearer validates payload typ=Bearer; unknown profile fails startup |
| AllowedClientIds | Nonempty public-client id allowlist, pace-flutter reference; validate azp or configured client_id claim after signature validation |
| RegisterScope / ReadScope | Distinct nonblank scope strings, default pace.identity.register / pace.identity.read; checked by named authorization policies |
| Registration / read limiter | Positive permits and window; defaults 60/120 permits per 60 seconds respectively; queue length zero |

Validate static options at startup without contacting the provider or database. Discovery/JWKS retrieval occurs through the standard bearer configuration manager. Unknown clients or invalid token profiles are authentication failures; absent permission is an authorization failure. The Keycloak reference uses azp. Alternative providers must explicitly select the trusted client-id claim shape and test it; do not accept ambiguous conflicting claim values.
