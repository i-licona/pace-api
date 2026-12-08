# SPEC-002 testing strategy and traceability

## Test hosts and invariants

Extend the existing PaceApiFactory with explicit configuration for deterministic OIDC discovery/JWKS and test-only endpoints/failure injection. Do not bypass JwtBearer for authentication acceptance tests. Local signing keys never leave the fixture. Use separate Production and Development hosts; keep the production pipeline identical. Unknown/throwing/status fixtures are never mapped by production Program. PostgreSQL tests use the existing PostGIS Testcontainers fixture. Concurrent HTTP clients each use an independent request scope/DbContext. Fake time or deterministic limiter lease fixtures avoid time-based sleeps.

For every generated problem assert actual status == body.status, application/problem+json, documented type/title/errorCode, nonempty traceId correlating with captured scope, instance without query, Cache-Control no-store, exactly one JSON value and no trailing content. Capture response ownership/writer invocation to prove at most one write. Success bodies must not acquire error extensions. HEAD is the bodyless exception; its status/headers are still asserted.

## Integration acceptance matrix

| ID | Required scenario | Expected assertions |
| --- | --- | --- |
| E01 | Unexpected InvalidOperationException; arbitrary ArgumentException and unknown DB fault | 500 internal_error, not 400; one safe log event |
| E02 | Application Validation result and compatibility typed validation exception | 400 validation_failed; errors + validationErrors; grouped deterministic keys, no attempted values |
| E03 | Malformed JSON, missing body, null body, invalid parameter and unknown JSON member | 400 invalid_request in both environments; no raw parser details |
| E04 | Unsupported request Content-Type; managed-pipeline size rejection | 415 unsupported_media_type / 413 payload_too_large |
| E05 | Expected application NotFound and allowlisted domain not-found exception | 404 resource_not_found |
| E06 | Unknown route | 404 endpoint_not_found through status pages; handler not invoked |
| E07 | Unsupported method on existing route | 405 method_not_allowed and correct Allow; no exception dependency |
| E08 | Conflict, known translated EF concurrency conflict and domain conflict exception | 409 mapped code; unrelated constraint failure remains 500 |
| E09 | Domain rule result and allowlisted domain exception | 422 business_rule_violated |
| E10 | Missing, malformed, expired, bad signature, wrong issuer/audience, future nbf, ID token, app-only token, missing/oversized subject | 401 authentication_required, preserved Bearer WWW-Authenticate; no challenge redirects or raw descriptions |
| E11 | Valid user token, missing named scope | 403 access_denied; Bearer insufficient_scope with expected scope; no false 401 |
| E12 | Direct endpoint ChallengeAsync / ForbidAsync | 401/403 from status fallback, preserved challenge; single writer |
| E13 | Authenticated application Forbidden and disabled identity | 403 access_denied / identity_disabled; scheme forbid runs before writing |
| E14 | Deterministic rate-limit rejection | 429 rate_limit_exceeded; Retry-After rounds up; missing estimate yields no invented header |
| E15 | Bodyless 400, 406, 418, 503 and other representative 4xx/5xx | Explicit known mapping or original status + http_error |
| E16 | Known transient database outage during identity operation | 503 service_unavailable; unclassified faults are 500 |
| E17 | Accept absent, */*, application/json, application/problem+json, text/html and application/xml | Same deterministic problem JSON through IProblemDetailsService |
| E18 | Existing error body, response already started, writer throws, RequestAborted cancellation | No second write; no appended problem or synthetic 499; failure observable without raw data |
| E19 | HEAD error path and body-prohibited 204/304 fixtures | HEAD error headers/status correct, zero bytes; no problem for 204/304 |
| E20 | Seeded secret in exception/message, SQL, URL query or token | Sentinel absent in Production response, logs and captured telemetry; trace correlation retained |
| E21 | Anonymous health/system; healthy and unhealthy readiness; OpenAPI environment policy | SPEC-001 success contracts remain; readiness 503 is application/problem+json with service_unavailable and traceId, exactly one write and anonymous access; healthy readiness payload stays unchanged |
| E22 | Actual signed JWT with deterministic discovery, JWKS rotation and provider outage | Rotation succeeds; cached trusted keys work; unknown keys fail closed 401 with no secret detail |
| I01 | First register; repeat register with another valid name | Both 200; same id/name, no profile update |
| I02 | Twenty simultaneous registrations same trusted identity | Exactly one User/link, all successful responses converge; rollback leaves no orphans |
| I03 | Distinct opaque issuer+subject pairs; same email if present | Case-sensitive identities never merged by email; wrong trusted issuer denied at API |
| I04 | GET me before/after registration | 409 identity_registration_required / 200; GET creates no records |
| I05 | Invalid/blank/overlong/control-character name; Unicode astral names at limits | 400 field errors, no writes; scalar counting matches stored constraints |
| I06 | Fresh migration and baseline upgrade | Identity constraints/FK/indexes correct; PostGIS remains installed; no startup migration |
| I07 | Read another identity via forged body fields or claims | Unknown body fields rejected; only validated actor used; no cross-user leak |

Use TestServer for normal managed-pipeline cases. Started-stream/abort/header timing cases require a small real Kestrel loopback host where TestServer cannot reproduce transport behavior; assert termination/no appended JSON rather than promising a replacement 500 after headers. Server/proxy rejections that never enter the middleware are documented exclusions, not incorrectly passing normalization tests.

## Unit and architecture tests

Domain tests: user creation invariants, Unicode scalar bounds, immutable identity association and active checks without database. Application handler/validator tests verify no store call on invalid inputs, explicit result selection, cancellation propagation and read-only query behavior. API-specific mapping tests live in IntegrationTests so UnitTests remains domain/application focused. Architecture tests enforce exact existing project graph and forbid ASP.NET Core, HttpContext, ProblemDetails, IResult, JWT/provider SDK and EF types in Domain/Application (FluentValidation is allowed in Application); no DbContext use from endpoints.

## Mandatory-decision coverage

| User decision | Design / implementation task anchor | Acceptance coverage |
| --- | --- | --- |
| 1–2 IExceptionHandler + registration/pipeline | plan central design; T014–T015 | E01, E05, E08–E09 |
| 3 AddProblemDetails + service writer | plan ownership; T012–T013 | E01–E20 invariant assertions |
| 4 RFC 7807 compatibility | error-catalog/OpenAPI; T013 | Shared schema assertions |
| 5 traceId/errorCode | error-catalog; T012–T013 | All body-carrying errors |
| 6 explicit mappings | error-catalog; T011, T014 | E01–E09, E13, E15–E16 |
| 7–8 FluentValidation/normalization | plan validation; T018–T022 | E02–E04, I05 |
| 9 JWT/external OIDC | oidc-flutter; T029–T030 | E10, E22 |
| 10–11 401/403/header semantics | plan authentication adapters; T031–T032 | E10–E13 |
| 12 ordinary status paths | plan status/limiter; T016, T033 | E06–E07, E14–E15 |
| 13 single write | responder ownership; T013 | E12, E17–E19 |
| 14 safe production output | log/sanitize design; T015 | E20 |
| 15 integration all categories | this matrix; T007, T018–T019, T023–T024 | E01–E22, I01–I07 |

## Completion gate

Run restore, Release build, Debug tests for all existing projects, architecture tests and SPEC-001 regressions; run new API/migration/identity cases. Ensure every matrix row has an automated test or explicitly documented transport fixture assertion. Validate OpenAPI and provider smoke-test checklist. The planning phase did not execute implementation tests. The subsequent 2026-11-22 implementation run passed 91 automated tests and the disposable provider protocol smoke test; see quickstart.md for evidence and remaining maintainer/mobile/release boundaries.


## Detailed-plan acceptance additions

- Assert DI scope validation: singleton handlers/writers must not capture request-scoped current actor, validators or context. Operation-local identity contexts must use the same provider/PostGIS configuration as readiness.
- For E18, force TryWriteAsync=false, writer failure before bytes and writer failure after bytes. Expect safe failure telemetry/aborted response and one writer attempt, never a fallback second serializer. These deliberately broken-output cases cannot promise a completed problem body.
- Verify precedence: anonymous malformed protected request → 401; authenticated missing scope + malformed body → 403; valid scope + exhausted limiter → 429; valid scope + invalid displayName → 400 without writes. A valid body for a disabled identity → 403; an invalid body is rejected by validation first.
- Verify unknown routes/methods remain 404/405 without fallback authorization intercepting them. Health checks remain anonymous and bypass limits; unhealthy readiness uses service_unavailable exactly once.
- Configuration matrix rejects missing audience/client allowlist, unsupported profile, invalid skew and insecure production metadata; startup option validation does not require a live discovery/JWKS/database endpoint.
- Race tests use explicit READ COMMITTED transaction with retries disabled and fresh-context recovery. Simulate response loss after commit and confirm registration retry returns the same id without a second user.
- Validate proposed ADR review/acceptance before implementation completion and explicit release prerequisites before production; neither is represented as an already-passing runtime check.
