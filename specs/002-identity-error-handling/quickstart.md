# SPEC-002 implementation validation guide

The SPEC-002 identity routes and error boundary are implemented; the verification record below documents the local evidence. Prerequisites: repository .NET 10 SDK, Docker, existing local .env with local-only password, implementation available and a disposable OIDC provider registration per contracts/oidc-flutter.md. Never paste bearer tokens into shared logs/history.

## Database and configuration

Start the existing database with `docker compose up -d --wait db`. Set ConnectionStrings__Pace as documented in the repository README. Configure Authority/Audience/RequireHttpsMetadata/AllowedAlgorithms/ClockSkewSeconds/AccessTokenProfile/AllowedClientIds as defined in contracts/oidc-flutter.md; Compose currently supplies none of these settings, so implementation must add documented environment passthrough without secrets. Deployment tooling must provide them before new binaries start; missing values deliberately fail startup.

Review and explicitly apply the new identity migration using the existing docs/database-migrations.md procedure (Pace.Infrastructure as both migration and startup project, using the existing design-time factory). Do not depend on API startup to migrate. Keep existing PostGIS data and migration history.

## Automated validation after implementation

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

Docker is required for PostgreSQL integration tests; authentication tests use local deterministic discovery/JWKS and real Bearer validation, not internet credentials. Run the full matrix in testing-strategy.md, including Production configuration and transport-specific cases. Test endpoints for fault injection must not exist in the deployed API.

## Manual smoke scenarios

1. Run the API through existing host/Compose instructions with explicit OIDC settings. Confirm anonymous /health/live, healthy /health/ready and /api/v1/system/info preserve SPEC-001 successful payloads, and OpenAPI remains Development-only.
2. GET /api/v1/identity/me without credentials: 401 Problem Details + Bearer WWW-Authenticate.
3. Acquire a user access token through native Authorization Code + S256 PKCE against the disposable provider. Validate the audience and delegated scopes via provider tooling without logging the token.
4. GET me before registration: 409 identity_registration_required. POST registrations with displayName: first and repeated valid calls return 200 and one stable id. GET me now returns that identity.
5. POST invalid displayName: 400 validation_failed, grouped field messages, unchanged identity rows. POST malformed JSON/unsupported content type: 400/415.
6. Use a valid token without the required permission: 403, preserve the documented scope challenge. Expired/wrong-audience/ID token: 401.
7. Unknown route: 404. Unsupported method: 405 + Allow. Exhaust configured limiter: 429 + Retry-After when known. Accept text/html still produces error JSON.
8. Disable the disposable identity through test administration/fixture only: 403 identity_disabled. Simulate database outage: identity operation 503, readiness returns 503 application/problem+json with service_unavailable and traceId, no connection details, and exactly one error document.

Record actual test commands/results in the implementation report. No current runtime readiness is implied by these planning artifacts.


## Explicit migration commands after implementation

Run from repository root with the local development ConnectionStrings__Pace already set using the existing README procedure. The design-time Infrastructure factory avoids requiring API/OIDC startup configuration.

```sh
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

After reviewing the generated SQL, for a disposable local database only:

```sh
dotnet tool run dotnet-ef database update --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

Do not execute these commands during planning or against production from a developer workstation. Run the documented managed deployment step for shared environments.


## Implementation verification — 2026-11-22

Implementation and automated verification completed locally; maintainer acceptance of the two Proposed ADRs remains T044. No production/shared database was migrated or external provider account modified. The only provider used for protocol smoke testing was a disposable local Docker realm.

| Check | Actual result |
| --- | --- |
| `dotnet restore Pace.sln` | Passed; added JWT Bearer 10.0.14, retained existing package pins |
| `dotnet format whitespace Pace.sln --no-restore` | Passed |
| `dotnet build Pace.sln --configuration Release --no-restore` | Passed, 0 warnings / 0 errors |
| `dotnet test --solution Pace.sln --configuration Debug` | 91 passed, 0 failed, 0 skipped; all three suites; 10.875 seconds final run |
| `docker compose config --quiet` with a disposable validation password | Passed; DB-only configuration does not require OIDC, API still validates OIDC at startup |
| `python3 scripts/validate-oidc.py` | Passed; disposable Keycloak 26.4.7, public-client code flow, state/nonce, correct/wrong S256 verifier, audience/scopes/token profile, JWKS rollover; container stopped/removed |
| Initial red tests | Both incompatible-Accept 404 and old readiness 503 contract failed before the error-boundary changes |

PostgreSQL/PostGIS acceptance uses Testcontainers, real EF migrations and real constraints. Twenty concurrent registration requests converge on one user/link with no orphan user rows. A separate disposable database is upgraded from InitialBaseline to AddIdentity, preserving PostGIS and leaving no pending model changes. The generated additive migration is `20261122235451_AddIdentity`.

### Acceptance evidence locations

- E01/E05–E09/E12/E15/E20: ErrorOwnershipTests and ErrorMappingTests exercise unexpected faults, explicit application mappings, bad-request exceptions, ordinary statuses, direct challenge/forbid, headers, sentinel-free responses/logs and a single safe unexpected-error log event.
- E02–E04/I05: ValidationProblemTests, RegisterIdentityValidationTests and RegisterIdentityHandlerTests cover invalid JSON/null/missing/unknown members, content type, scalar-aware names, grouped fields and no persistence writes. Managed 413 is injected through the same ASP.NET BadHttpRequestException path; upstream server/gateway rejections remain outside managed-pipeline guarantees.
- E10/E11/E22: AuthenticationProblemTests uses real JWT Bearer validation with deterministic discovery/JWKS, signed valid/invalid tokens, client/profile/issuer/audience/lifetime checks, scope 403, published old/new keys, cached-key outage behavior and rejected unknown keys. Real provider JWKS rollover is separately verified by the disposable Keycloak script.
- E13/E14/E16: IdentityEndpointsTests, RateLimitProblemTests and ErrorMappingTests verify inactive accounts, limiter 429/Retry-After/health bypass and real refused database connection → 503. The known EF transient exception wrapper is translated; arbitrary InvalidOperationException remains 500.
- E17–E19: ErrorMappingTests covers all documented Accept variations; ErrorOwnershipTests, ProblemWriterFailureTests and StartedResponseTests cover duplicate writes, failed service/writer, existing bodies, HEAD/body-prohibited output and actual Kestrel response termination.
- E21/I01–I07: SystemEndpointsTests, IdentityEndpointsTests, IdentityPersistenceTests and OpenApiContractTests cover preserved successes, changed readiness 503, registration/read/retry/race behavior, exact issuer/subject matching, invalid-input zero writes, migrations/PostGIS and documented security/error metadata.
- Detailed-plan additions: RequestPrecedenceTests, DependencyConfigurationTests and the architecture tests verify order, configured provider lifetimes, invalid options/startup rejection, existing production graph and inner-layer independence.

The current identity slice returns explicit application errors; no unused domain/application exception hierarchy was invented merely to populate tests. Domain invariant ArgumentExceptions indicate programming mistakes if application validation was bypassed and remain unexpected 500 faults. Conflict/422 mappings are exercised through test-host-only result routes; this slice has no business update operation requiring an EF concurrency token.

### Remaining review and release boundaries

T044 is pending maintainer review of ADR-0002 and ADR-0003. The implementation comparison is recorded in both ADRs, whose status is still Proposed. Native Flutter OS-browser/deep-link/secure-storage tests belong to the mobile repository; the provider protocol harness does not claim to execute Flutter. Deployment authority/client/redirect values, production retention/deletion, TLS/encryption and backup/capacity policies are operator/mobile release responsibilities, not inferred from local test success. API startup never migrates a database.
