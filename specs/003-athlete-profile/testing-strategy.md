# SPEC-003 acceptance and testing strategy

No implementation/test execution is claimed by this planning document. Use existing test projects, real JWT Bearer fixtures and PostgreSQL/PostGIS Testcontainers. Native Flutter UI/provider reconfiguration is not part of this feature; no production credentials are used by tests.

## Unit coverage

- Username: ASCII normalization, 3/24 boundaries, first letter, allowed underscore/period/digits, forbidden whitespace/unicode and reserved set. Domain equality compares canonical values.
- DisplayName: outer Unicode trim, preserved internal spacing/accents, control rejection, scalar rather than UTF-16/grapheme boundaries2/60.
- Measurements: null and inclusive bounds, zero/negative/out-of-range, 2versus3 fractional digits including trailing zeros; reject rather than round; clearing requires an explicit field change.
- Distance preference: create omission defaults, null/unknown invalid, supported values unchanged in canonical storage units.
- Aggregate: immutable owner/id/creation timestamp; valid candidate applied atomically; invalid candidate leaves original object unchanged; one new version/time for a real multi-field change; no-op unchanged.
- Application: current identity resolver success/disabled/unregistered/outage; handlers consume only public identity/repository ports; cancellation and validation failure do not call persistence; changed-username precheck excludes own profile id.
- HTTP adapters (in IntegrationTests): OptionalField omitted/null/value matrix, duplicate/unknown fields, enum strings/type errors, exact ETag codec/parser behavior and success-only header mapping.

## Integration matrix

| ID | Scenario / related spec | Required outcome |
| --- | --- | --- |
| A01 | Eligible create with required fields (US1/FR004) | 201, normalized profile, nullable measurements/default Kilometers, Location me, strong ETag, no-store |
| A02 | Full valid create + independent read (US1/US2) | Values/time/version persist; no identityId/version in JSON; ETag returned |
| A03 | Missing/invalid create fields, username/name/unit/measurement boundaries | 422 validation_error, safe errors/validationErrors, no rows written |
| A04 | Duplicate profile for owner | 409 athlete_already_exists, original unchanged |
| A05 | Username collision/case differences | 409 username_already_taken; canonical uniqueness maintained |
| A06 | Twenty concurrent creates for same owner | One201, other409 owner conflicts; one profile, zero orphan rows |
| A07 | Twenty owners racing one normalized username | One201; remaining username409; exactly one stored owner |
| A08 | Current-owner read absent/existing (US2) | 404 athlete_not_found or200 with current ETag; zero read side effects |
| A09 | Partial patch subset |200 new ETag/time; exactly supplied changed fields updated; id/owner/creation stable |
| A10 | Omitted versus explicit null values | Omitted preserved; measurement null clears; required null422; no partial mutation |
| A11 | Empty object, root null, missing body, invalid syntax/types, duplicate/unknown property | Empty object422; other malformed/unsupported input400 as contracts/behavior.md specifies |
| A12 | Missing/empty/malformed/list/wildcard If-Match | Missing428; remaining unsupported/invalid400; no writes |
| A13 | Weak tag, old tag, unknown/case-changed opaque tag |412 athlete_concurrency_conflict; exact ordinal comparison |
| A14 | Two changed patches with same current ETag | One200 and one412; no lost update; winner's state persists |
| A15 | Simultaneous renames from different profiles to one name | One200, one409; losing profile/version/time unchanged |
| A16 | No-op patch/current revision and race with another writer |200 same ETag/time when final conditional check succeeds;412 if already superseded; no UPDATE in no-op path |
| A17 | Forged owner/id/version property or foreign owner's ETag |400 for unsupported body fields; foreign token never selects a foreign profile; no private leak |
| A18 | Missing/expired/invalid user token |401 authentication_required + preserved WWW-Authenticate; no custom athlete auth middleware |
| A19 | Inactive/unregistered local identity, including existing profile |403 identity_disabled /409 identity_registration_required; no implicit writes |
| A20 | Trusted active identity without Identity endpoint scopes |Athlete self use cases succeed; existing Identity scope requirements remain unchanged |
| A21 | Named unique failure versus unrelated constraints |Correct known409 only for two named unique constraints; unrelated/unclassified errors500 |
| A22 | Refused/temporary PostgreSQL connection and known EF wrapper |503 service_unavailable, no raw SQL/host/password; unexpected bugs remain500 |
| A23 | Unknown fault/validation diagnostics with seeded private sentinels |Safe500 or422; body/log/trace captures contain no names/measurements/attempted values/credentials |
| A24 | All generated error categories |Shared type/status/errorCode/traceId/query-free instance; one document; errors grouped; Identity validation400 untouched |
| A25 | Unsupported content type/managed size/limiter/method |415/413/429/405 shared codes; retain Retry-After/Allow/challenge where applicable; health bypass unchanged |
| A26 | Fresh migration and existing baseline+identity upgrade |Own schema, unique/FK/check/index/concurrency configuration; PostGIS/Identity intact; no startup migration |
| A27 | Direct database invalid scale/range/username/reserved/owner inserts |Database rejects independently, including 82.500 scale3 without rounding; same owner/username cannot duplicate |
| A28 | ETag/location/cache and OpenAPI |Exact three routes, no public lookup, required headers/patch semantics/errors/security match contract; no fixture routes published |
| A29 | Failure precedence |Invalid JWT before binding; malformed syntax400 before application; well-bound inactive403; absent profile404 before revision; invalid fields422 before revision; valid fields + absent revision428 |
| A30 | Full SPEC-001/SPEC-002 regression and architecture checks |Prior healthy/503 readiness, system/auth endpoints and exact production graph remain unchanged |

Known domain failures are result/invariant cases, not a requirement to invent unused exception classes. Error tests use the actual shared responder/service, never a parallel test-only serializer. Real connection/transaction constraints must not be replaced with EF InMemory providers. Mock ports are only for isolated Application tests.

## Deterministic concurrency and privacy evidence

Use barriers at repository preflight/save boundaries to force races rather than relying on timing/sleeps. Each HTTP request/context is independent. After failures, use a fresh context to verify data, revision and timestamps. Count profiles/owners before and after; ensure discarded candidates do not appear. Exercise two API hosts against one test database to prove constraints are not in-process locks. No-op query/lock behavior is verified with captured test query metadata, never production SQL logging.

Capture safe application logs/traces and seed distinct private sentinels; responses only disclose owner data on success. Success/error cache policy is no-store. Fault-injection endpoints exist only in the test host and are excluded from production registration/OpenAPI. Reuse Kestrel started/aborted-response cases from SPEC-002 rather than a new error writer. Existing token trust and challenge tests remain required even though authentication is unchanged.

## Architecture enforcement

Domain cannot reference EF/ASP.NET/Npgsql/JWT/FluentValidation/HTTP error types. Application cannot reference Infrastructure/Api or HTTP serialization types; FieldChange/RevisionCondition are plain records. Endpoint types cannot depend on PaceDbContext. Athlete handlers/repository cannot query identity sets: handlers depend only on ICurrentIdentityResolver and repository, and the repository accesses only the Athlete set. Infrastructure's metadata FK to User is permitted; Identity-owned resolution remains in its own contract implementation. Preserve exact production reference edges and no new production project.

## Verification gate

During implementation run restore, Release build, all three Debug test projects and the documented manual smoke scenarios. Map every row above to actual tests/results in quickstart.md, review generated SQL and the proposed ADR, and verify all acceptance criteria. No new benchmark/SLA claim follows from correctness tests; production privacy/retention/deployment requirements remain release gates. This planning phase runs document/contract consistency checks only.
