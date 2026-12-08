# SPEC-003 implementation validation guide

The Athlete routes are implemented; executed verification and acceptance evidence follow below. Prerequisites: repository .NET10 SDK, Docker, existing SPEC-002 local environment/OIDC registration and the implemented SPEC-003 feature. No production credential is needed for automated tests.

## Restore, build and test after implementation

Run from repository root:

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

Use the existing Testcontainers/PostGIS and signed-JWT fixtures; no live external provider dependency is added to CI. Add tests from testing-strategy.md and record actual results when executed. Executed results are recorded below.

## Explicit local migration validation

Supply the local ConnectionStrings__Pace using the existing README/environment procedure. Infrastructure remains both project and startup-project, so EF tooling does not need API/OIDC startup.

```sh
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

After reviewing SQL, apply only to a disposable/local development database:

```sh
dotnet tool run dotnet-ef database update --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

Shared/production migrations use the existing controlled deployment step; never API startup. Confirm PostGIS/Identity baseline migrations remain and the new schema/index/check definitions match data-model.md. The additive migration was generated during implementation and applied only by tests to disposable databases.

## Manual HTTP smoke flow after implementation

1. Start existing database/API through repository instructions with valid SPEC-002 OIDC configuration; obtain a user access token without logging it. An active local Identity must already exist; this feature does not alter onboarding/authentication.
2. POST /api/v1/athletes with username/displayName. Expect201, complete profile, optional null measurements/default Kilometers, Location /api/v1/athletes/me, opaque ETag and no-store.
3. GET current profile as owner:200 with identical data/ETag; repeated reads do not mutate state. A different active owner without a profile receives404, never the first owner's data.
4. PATCH only displayName/weightKg with the exact If-Match:200, new ETag, other fields unchanged. Send explicit weightKg:null to clear; omit heightCm to preserve it.
5. Submit a no-op using the current token:200 with same ETag/time. Reuse an older token after a real change:412; omit header:428; wildcard/list unsupported400; weak tag412. See contracts/behavior.md for detailed precedence.
6. Invalid/reserved/whitespace username, overlong Unicode name, unsupported unit or range/scale error:422 validation_error with field messages and unchanged stored profile. Missing body/malformed JSON/unknown owner property:400 invalid_request; wrong content type415.
7. Repeated create:409 athlete_already_exists. Another owner requests the same canonical name:409 username_already_taken. Two edits with one old revision: one succeeds, one412.
8. No/invalid token401; inactive Identity403; unregistered local identity409. Keep challenge headers and central Problem Details; never include attempted measurements or raw persistence errors.
9. Verify existing health/system/Identity endpoints and Development-only OpenAPI unchanged. New OpenAPI routes/security/errors/headers match contracts/openapi.yaml; private success and error responses are no-store.

Native Flutter deep-link/secure-storage flows are already defined by SPEC-002 and are not reimplemented here. Record actual concurrency/migration/privacy outcomes and any remaining ADR/release review in implementation evidence, keep implementation evidence separate from the original design instructions.

## Implementation evidence — 2026-11-28

Baseline before production changes: `dotnet restore Pace.sln` passed; `dotnet build Pace.sln --configuration Release --no-restore` passed with zero warnings/errors. Initial Debug run: 80/91 passed, 11 infrastructure failures because Docker was stopped. Started Docker Desktop, repeated `dotnet test --solution Pace.sln --configuration Debug`: **91/91 passed**, no skips (10.858s). Existing package pins and four-project reference graph reviewed; no additional dependency required.

Resolver test-first checkpoint: new resolver tests fail compilation because CurrentIdentityResolver does not yet exist; behavioral verification follows implementation.

## Implementation and acceptance review — 2026-11-30

Preserved the four production projects, existing package pins, JWT trust/scopes, Identity storage/contracts and central response ownership. Added only the approved athlete aggregate, slices, private endpoints, Identity-owned resolver and additive `20261130172053_AddAthleteProfiles`. No shared database migration, production deployment, external provider/account mutation or native Flutter change was performed.

Executed test-first checkpoints: resolver tests initially did not compile without its contract; shared-error tests failed for seven missing mappings; ten create-contract cases failed before POST existed; GET failed before its route existed; binding tests detected quoted numeric input and an empty-header fixture discrepancy; OpenAPI failed before the header/schema transformers; unsupported JSON-suffix media tests failed before local BindAsync rejected their media type. Later tests verified the corrected behavior. No passing placeholder implementation was introduced.

The media check lives in API request-contract binding and runs before deserialization. `TestRequestBody` explicitly replaces TestServer's pipe and body-detection feature so managed413 and present-empty-header tests exercise real request binding rather than an empty fixture body. The managed413 case simulates a body-reader limit exception at the real route; proxy-generated responses outside ASP.NET are not claimed.

### Executed acceptance mapping

| Acceptance | Automated evidence (tests/Pace.IntegrationTests unless noted) |
|---|---|
| A01–A05 | CreateAthleteEndpointTests:201, public8-field JSON, default/null preference, normalized/colliding names, post-trim60, safe422 and zero invalid-create rows. AthleteValueTests adds scalar/range/scale boundaries. |
| A06–A07 | AthleteCreationRaceTests: twenty concurrent inserts gated after preflight across two hosts; exactly one201 and nineteen typed409; fresh-context owner/name counts equal1. Same owner and same name are deliberately tested together. |
| A08 | GetCurrentAthleteEndpointTests: absent404, fresh-host owner read, repeated reads with identical data/ETag and another owner404. |
| A09–A11 | UpdateAthleteEndpointTests and UnitTests/AthleteUpdateTests: subset/clear/omission, atomic validation, unsupported/duplicate members, missing/root-null/type/body cases, stable id/creation and no-op revision/time. |
| A12–A13 | UpdateAthleteEndpointTests revision matrix: missing428, empty/malformed/list/wildcard400, weak/unknown/case/stale412; exact strong success. Empty header is injected through TestServer because HttpClient omits empty header values. |
| A14–A15 | AthleteUpdateConcurrencyTests: actual save barriers across two hosts; one200/one412 for the same revision and one200/one409 for renames; loser revision retained. |
| A16 | AthleteNoOpTests: captured SQL contains owner+version FOR UPDATE and no UPDATE; final check rejects a revision superseded after preflight; endpoint no-op retains JSON/ETag/time. |
| A17–A20 | AthleteAuthorizationTests, AthleteTransportTests and field-binding cases: all real methods401/403/409, preserved Bearer challenge, active owners without Identity scopes, rejected owner/id/version fields, foreign revision412 and unchanged other-owner data. Existing JWT suite verifies signature/issuer/audience/client/lifetime trust. |
| A21–A22 | AthleteInfrastructureFailureTests: only named owner/name23505 classify409; unrelated constraint500; known EF/Npgsql transient wrapper503; real localhost refused connection503. |
| A23–A24 | AthletePrivacyTests capture real payload/token sentinels in logs and Activity tags/events; AthleteProblemDetailsTests and shared regression suites verify traceId, query-free instance, safe grouped fields, single document and unchanged Identity400. |
| A25 | AthleteTransportTests: missing body400, valid and malformed unsupported media415, simulated managed body-reader413. AthleteRateLimitTests: all three429 policies/Retry-After, ordinary405/Allow, anonymous health unaffected. AthleteRateConfigurationTests reject zero/negative settings. |
| A26–A27 | AthletePersistenceTests plus existing PostgisAndMigrationTests/IdentityPersistenceTests: fresh and baseline upgrade paths, no pending model change, PostGIS intact, unconstrained numeric, direct scale/range/name/unit checks, restricted owner FK and orphan rejection. |
| A28 | AthleteOpenApiContractTests compare generated paths/operation IDs/public fields with contracts/openapi.yaml and behavior.md; schemas include presence semantics, headers/security and no public lookup/test routes/304. |
| A29 | AthleteFailurePrecedenceTests: authentication → binding → eligibility → profile → fields → revision, with documented statuses. |
| A30 | Full solution tests and Release build; exact graph and compiled dependency rules, repository source boundary review, no added production package/project. |

### Functional and success criteria review

FR001–FR003/FR021: owner resolution, authorization and privacy tests. FR004–FR009: create/domain/value and database checks. FR010/FR024: private fresh-host reads and persisted edits. FR011–FR014: partial-update/revision/no-op/atomic tests. FR015–FR016: two-host uniqueness/concurrency and direct database constraints. FR017–FR020: shared error/header/regression suites. FR022: generated/static API contract comparison and client docs. FR023/FR025: all prior tests plus real PostgreSQL and architecture gates.

SC001–SC003: eligible creation/uniqueness/read evidence above. SC004–SC006: field/revision/boundary/candidate atomicity tests. SC007–SC008: cross-owner/privacy/error-correlation captures. SC009: independent host reads after creation and edits. SC010: final build/test results below. These are correctness checks, not a production throughput benchmark.

### Migration and query review

Generated idempotent SQL to `/tmp/pace-003-migrations.sql` with Infrastructure as project/startup-project; reviewed its additive Athlete section (two unique indexes, eight named checks, ON DELETE RESTRICT, numeric without typmod). No ALTER/DROP of previous business tables occurs in the new migration. Ran `migrations has-pending-model-changes`: no model changes since the last migration. Tests apply fresh/upgrade migrations only in disposable Testcontainers databases.

Owner and canonical-name lookups match their unique indexes; query inspection confirms operation-local contexts, one atomic INSERT, version-conditional UPDATE and owner/version locked SELECT only for no-op. Test SQL capture verifies no UPDATE for no-op; production EF/Npgsql diagnostic logging remains suppressed. No query-plan/capacity SLA or deployment-time benchmark is claimed.

The documented HTTP smoke flow is exercised by the endpoint suites using real signed-JWT discovery and PostgreSQL, including new-host persistence; a live provider/mobile UI smoke was not repeated because provider/auth flow is unchanged.

### Review and release state

ADR-0004 implementation reviewed against code and kept **Proposed**, pending PACE maintainer acceptance. Prior ADR states remain unchanged. Before deploying, apply the approved additive migration explicitly, configure the existing OIDC issuer/audience/client and establish retention/deletion, TLS/encryption, backup/restore policy. Binary rollback retains athlete data; no destructive rollback or production deployment is included.

### Final executed gates — 2026-11-30

| Command | Result |
|---|---|
| `dotnet restore Pace.sln` | Passed; existing dependencies up-to-date; no package/project added. |
| `dotnet build Pace.sln --configuration Release --no-restore` | Passed; **0 warnings,0 errors**. |
| `dotnet test --solution Pace.sln --configuration Debug` | **201 passed,0 failed,0 skipped** across Unit/Integration/Architecture (24.866s); real disposable PostgreSQL/PostGIS and signed JWT fixtures. |
| `dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output /tmp/pace-003-migrations.sql` | Generated and reviewed without connecting to shared databases; design-only local connection configuration. |
| `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure` | Passed: no changes since the last migration. |

T001–T056 are complete with the evidence above. All16 spec-quality checklist items remained checked and unmodified. No `.specify/extensions.yml` exists, so no pre/post extension hook was registered. All A01–A30 and FR001–FR025 have the mappings above; ADR acceptance and production release decisions remain outside the completed implementation.
