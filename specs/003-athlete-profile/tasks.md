# Tasks: SPEC-003 — Athlete Profile Management

**Input**: [plan.md](plan.md), [spec.md](spec.md), [data-model.md](data-model.md), [research.md](research.md), [API contract](contracts/openapi.yaml), [behavior contract](contracts/behavior.md), [testing strategy](testing-strategy.md) and [quickstart](quickstart.md).
**Generated**: 2026-11-28.
**Status**: All 56 implementation tasks complete and verified. Final result:201 tests passed, zero skips; Release build zero warnings/errors. Actual evidence and acceptance mapping are in quickstart.md.
**Tests**: Explicitly required by the specification. Write each story's tests before its implementation; use minimal real contracts if needed to compile, then record meaningful behavioral failures. Never replace this with placeholder passing tests.
**Format**: `- [ ] Tnnn [P?] [USn?] Description with concrete repository-relative file paths`.
**Preservation**: Existing four production projects, packages, Identity/JWT behavior and central response ownership remain. Original task generation performed no code, migration or test execution; implementation results are recorded separately in quickstart.md. No branch or external account mutation was made.

## Execution rules

- P1 privacy (US4) and shared errors (US5) precede the P1 create/read operations because every exposed operation requires them. Their phases use isolated ports/test-host routes until actual profile routes exist; end-to-end assertions are completed again in the final phase. P2 update (US3) comes last among stories.
- Dependencies listed on each task are mandatory; sequential unmarked tasks that edit the same file are serialized even if not every earlier task is repeated as a direct dependency.
- [P] identifies disjoint test/model files whose listed prerequisites are complete. It is a parallelization opportunity, not permission to edit Program.cs, DI, a mapper or a shared fixture concurrently. No extra agent/process is required to follow this plan.
- Test-only hooks/routes must stay in tests and out of production/OpenAPI. Real PostgreSQL/EF and real signed JWT Bearer validation are mandatory where the semantics matter. Prior quality-checklist markers are not implementation completion state.

## Phase 1: Setup — Preserve the existing foundation

**Goal**: Confirm the implementation baseline and existing tool/dependency graph before adding Athlete code.

**Independent test / checkpoint**: SPEC-001/SPEC-002 baseline evidence is recorded; no new production package/project is introduced.

- [X] T001 Run existing restore, Release build and all three Debug test suites using Pace.sln; record actual baseline commands/results and existing failures in specs/003-athlete-profile/quickstart.md. Do not claim a passing baseline from historical SPEC-002 results.
- [X] T002 Verify Directory.Packages.props, src/Pace.Application/Pace.Application.csproj, src/Pace.Infrastructure/Pace.Infrastructure.csproj, src/Pace.Api/Pace.Api.csproj and tests/Pace.UnitTests/Pace.UnitTests.csproj already provide the planned libraries/test references. Preserve package pins, exact production edges and four projects; no mediator, patch package, new DbContext or generic repository. Dependencies: T001.

## Phase 2: Foundational — Test fixtures and shared plain contracts

**Goal**: Prepare disjoint test infrastructure and transport-free input states required by the stories.

**Independent test / checkpoint**: Fault/race fixtures remain test-only; no production Athlete operation is exposed yet.

- [X] T003 Extend tests/Pace.IntegrationTests/Infrastructure/PaceApiFactory.cs and add tests/Pace.IntegrationTests/Infrastructure/AthleteTestData.cs to provision registered active/inactive/unregistered identities and two owners using the existing signed-JWT discovery/PostGIS fixtures. Reuse the real Bearer scheme; no production tokens or implicit profile registration. Dependencies: T002.
- [X] T004 [P] Add tests/Pace.IntegrationTests/Infrastructure/AthleteRaceGate.cs for deterministic barriers at repository preflight/save boundaries, independent request contexts and two-host/same-database races; keep hooks injectable/test-only and avoid sleep-dependent assertions. Dependencies: T002.
- [X] T005 Add src/Pace.Application/Athletes/FieldChange.cs and RevisionCondition.cs: FieldChange has "IsSpecified and optional Value; no JSON attributes/types; missing differs from explicit null"; revision states are Missing/Invalid/NonMatching/Exact with an optional expected Guid and no header/HTTP types. Supply only real contracts, not unimplemented success stubs. Dependencies: T002.

## Phase 3: User Story 4 — Protect my data (P1, required foundation)

**Goal**: Establish trusted internal-owner resolution and authenticated-self policy before any profile route ships.

**Independent test / checkpoint**: Resolver cases are independently tested using public Identity ports; authenticated test-only self routes reject missing/inactive/unregistered identities. Full private profile checks are repeated on actual routes in final verification.

- [X] T006 [P] [US4] Add tests/Pace.UnitTests/Identity/CurrentIdentityResolverTests.cs for active owner Guid, propagated identity_disabled/identity_registration_required/service_unavailable and cancellation. Assert the resolver uses existing actor/store contracts without registering users or invoking another handler. Dependencies: T003.
- [X] T007 [P] [US4] Add tests/Pace.IntegrationTests/Athletes/AthleteAuthorizationTests.cs and test-only self-route fixtures in tests/Pace.IntegrationTests/Infrastructure/AthleteAuthorizationFixture.cs for existing Bearer trust/challenges, active-owner resolution and no requirement for identity.read/identity.register scopes. Seed active/inactive owners in PostgreSQL; finish real-route assertions after create/read/patch exist. Dependencies: T003. Acceptance: A18, A19, A20.
- [X] T008 [P] [US4] Extend tests/Pace.ArchitectureTests/LayerDependencyRulesTests.cs and ProjectReferenceRulesTests.cs to reject Domain EF/ASP.NET/Npgsql/JWT/FluentValidation/HTTP dependencies, Application outer-layer/JSON/HTTP dependencies, endpoint DbContext use and Athlete-handler direct Identity persistence dependencies. Add explicit repo-review assertions for only Athlete set access; permit Infrastructure metadata FK to User. Dependencies: T002. Acceptance: A30.
- [X] T009 [US4] Add src/Pace.Application/Identity/ICurrentIdentityResolver.cs and CurrentIdentityResolver.cs: scoped ResolveAsync returns Result<Guid>, composes existing ICurrentActor and IIdentityStore.FindAsync, returns only active local id and propagates known errors unchanged. Never derive an internal Guid from sub or read claims/private tables in Athlete handlers; register in src/Pace.Application/DependencyInjection.cs. Dependencies: T006.
- [X] T010 [US4] Add athletes.self requiring the existing authenticated user in src/Pace.Api/Authentication/JwtBearerConfiguration.cs. Do not change issuer/client/profile validation, Identity scope policies, provider configuration or global fallback authorization. Active-local eligibility remains in each handler through the resolver, not a JWT/DbContext policy. Dependencies: T007, T009.

## Phase 4: User Story 5 — Consistent profile errors (P1, required foundation)

**Goal**: Append the accepted error mappings while retaining shared response ownership and existing contracts.

**Independent test / checkpoint**: Test-only result routes validate 404/409/422/412/428, shared errors, headers and unknown-result500 without needing a production Athlete aggregate.

- [X] T011 [P] [US5] Add tests/Pace.IntegrationTests/Athletes/AthleteProblemDetailsTests.cs for the accepted code/status table, grouped safe errors, query-free instance, traceId, one JSON document and no uppercase aliases. Assert Identity validation_failed remains400, Athlete validation_error is422, unknown results fail500, and existing challenge/forbid/status/writer-failure behavior remains unchanged. Dependencies: T003. Acceptance: A24.
- [X] T012 [P] [US5] Add tests/Pace.IntegrationTests/Athletes/AthletePrivacyTests.cs using captured logs/traces and distinct name/height/weight/token sentinels; exercise test-only fault/result routes and later actual profile routes. Assert failures expose no attempted values, full bodies, SQL or credentials and remain safely traceable. Dependencies: T003. Acceptance: A23.
- [X] T013 [US5] Extend src/Pace.Application/Common/ApplicationError.cs with only the planned transport-free PreconditionRequired and PreconditionFailed categories; retain existing kinds, Result invariants and ValidationFailure "field, rule code and safe message; never attempted value". Add stable Athlete error constants in src/Pace.Application/Athletes/AthleteErrors.cs, without HTTP integers/ProblemDetails. Dependencies: T011, T005.
- [X] T014 [US5] Extend src/Pace.Api/ErrorHandling/ErrorCatalog.cs additively: athlete_not_found404, athlete_already_exists409, username_already_taken409, validation_error422, precondition_required428, athlete_concurrency_conflict412 and Validation/invalid_request400 for unsupported revision selectors. Retain shared SPEC-002 codes/statuses and fail-closed defaults; no middleware, exception-message matching or second serializer. Dependencies: T013.
- [X] T015 [US5] Verify src/Pace.Api/ErrorHandling/ApplicationResultMapper.cs, ApiProblemResponder.cs and src/Pace.Api/Authentication/ProblemDetailsAuthorizationResultHandler.cs handle the appended results through the existing service/writer and scheme Forbid path; change only genuine integration gaps demonstrated by AthleteProblemDetailsTests.cs. Keep error body/headers unwritten until the existing responder owns them. Dependencies: T014, T012.

## Phase 5: User Story 1 — Create my athlete profile (P1)

**Goal**: Create one validated, owner-scoped profile with independent database uniqueness and protected success output.

**Independent test / checkpoint**: A01–A07 pass using real PostgreSQL and a trusted active local owner. Creation has mandatory US4/US5 protections; no read/patch production dependency is needed to prove storage and returned data.

- [X] T016 [P] [US1] Add tests/Pace.UnitTests/Athletes/UsernameTests.cs, DisplayNameTests.cs and PhysicalMeasurementsTests.cs for ASCII normalization/3–24 boundaries/first-letter/whitespace/reserved rules, 2–60 Unicode scalars/control/trim behavior, inclusive height/weight bounds, nulls and scale2 versus scale3 including82.500. Add DistanceUnitTests.cs for the two allowed units. Dependencies: T005.
- [X] T017 [P] [US1] Add tests/Pace.UnitTests/Athletes/CreateAthleteHandlerTests.cs and AthleteCreationTests.cs for validation before persistence, immutable owner/id/creation, default preference, eligible/disabled/unregistered owners, owner-conflict precedence before username preflight and cancellation. Reuse a controlled TimeProvider; no database needed for invariants. Dependencies: T009, T013.
- [X] T018 [P] [US1] Add tests/Pace.IntegrationTests/Athletes/CreateAthleteEndpointTests.cs for POST201/full JSON/Location/ETag/no-store, valid optional fields, omitted preference versus explicit null, duplicate owner/username conflicts and invalid-input zero writes. Use direct fresh-context storage assertions before GET exists; no fault route in production. Dependencies: T003, T010, T015. Acceptance: A01, A03, A04, A05.
- [X] T019 [P] [US1] Add tests/Pace.IntegrationTests/Athletes/AthleteCreationRaceTests.cs: twenty requests for one owner yield one201 and remaining owner409; twenty owners racing one canonical username yield one201 and remaining username409. Use barriers/two hosts and fresh-context counts to prove no orphan profiles or in-process-only guarantee. Dependencies: T004, T003. Acceptance: A06, A07.
- [X] T020 [P] [US1] Add tests/Pace.IntegrationTests/Athletes/AthletePersistenceTests.cs for fresh and baseline+Identity migration upgrade, PostGIS/Identity preservation, named constraints, owner FK restrict, direct inserts with duplicate owner/name, uppercase/invalid/reserved names, nullable/range/scale checks and rejected82.500 without rounding. Assert generated model has no pending changes. Dependencies: T003. Acceptance: A26, A27.
- [X] T021 [US1] Add src/Pace.Domain/Athletes/Username.cs and DisplayName.cs value objects with equality and shared domain rule validation. Enforce "Required; canonical ASCII lowercase, 3–24 chars; first letter a–z, remaining a–z/0–9/underscore/period; unique ux_athletes_username" and "Required; trimmed outer Unicode whitespace; 2–60 Unicode scalar values; no controls; preserve internal spacing and accents; not unique". Reject username whitespace before ASCII lowercase normalization; reserved set is admin/administrator/support/pace/system/official/root. Domain uniqueness is persisted separately, not a framework dependency. Dependencies: T016.
- [X] T022 [P] [US1] Add src/Pace.Domain/Athletes/PhysicalMeasurements.cs and DistanceUnit.cs: Height "Nullable; if present 80–250 inclusive and decimal scale<=2; reject rather than round"; Weight "Nullable; if present 20–350 inclusive and decimal scale<=2; reject rather than round"; unit "Required; only Kilometers or Miles; create omission defaults Kilometers, explicit null invalid". Use decimal/UTC-independent plain domain values; no rounding, medical classification or runtime-configuration dependency. Dependencies: T016.
- [X] T023 [US1] Add src/Pace.Domain/Athletes/Athlete.cs CreateProfile with "Primary key; server-generated nonempty Guid; immutable; no database generation", owner "Required; immutable; unique ux_athletes_identity_id; FK identity.users(id), ON DELETE RESTRICT", creation "Required; DateTime.Kind.Utc; immutable; supplied by TimeProvider-derived UTC instant", update "Required; initially creation instant; changes once per committed actual mutation; >= created_at_utc", and version "Required/nonempty; initial random Guid; IsConcurrencyToken; ValueGeneratedNever; changes once per committed actual mutation". Keep private setters, no Identity navigation/HTTP/ORM attributes, no generic aggregate base or unused events. Dependencies: T021, T022, T017.
- [X] T024 [US1] Add src/Pace.Application/Athletes/IAthleteRepository.cs and AthleteDto.cs for owner-scoped detached lookup, canonical-name availability (excluding own id) and atomic create. Add the conditional save/no-op member only together with its real US3 implementation, so this stage compiles without NotImplementedException or a fake success stub. DTO has id/username/displayName/nullable measurements/unit/UTC timestamps plus internal Version for header mapping; no public IdentityId, IQueryable/DbContext or HTTP serialization type. Dependencies: T023.
- [X] T025 [US1] Add src/Pace.Application/Athletes/CreateAthlete/CreateAthleteCommand.cs and CreateAthleteValidator.cs. Reuse domain rules with FluentValidation ValidateAsync and safe camelCase failures; required username/name, omitted unit default versus explicit null invalid, decimal scale preserved, unknown unit string422. Expected input errors return validation_error; never rely only on EF checks. Dependencies: T024.
- [X] T026 [US1] Add src/Pace.Infrastructure/Persistence/Configurations/AthleteConfiguration.cs and extend src/Pace.Infrastructure/Persistence/PaceDbContext.cs only with the Athlete set. Map athletes.athletes and named constraints per data-model.md: id "Primary key; server-generated nonempty Guid; immutable; no database generation"; identity_id "Required; immutable; unique ux_athletes_identity_id; FK identity.users(id), ON DELETE RESTRICT"; username "Required; canonical ASCII lowercase, 3–24 chars; first letter a–z, remaining a–z/0–9/underscore/period; unique ux_athletes_username"; display_name "Required; trimmed outer Unicode whitespace; 2–60 Unicode scalar values; no controls; preserve internal spacing and accents; not unique"; height/weight nullable numeric without typmod and inclusive80–250/20–350 with scale<=2; unit "Required; only Kilometers or Miles; create omission defaults Kilometers, explicit null invalid"; UTC/Version constraints remain exactly as the aggregate task. Configure Version IsConcurrencyToken/ValueGeneratedNever, C username collation and no redundant unique-column indexes. Dependencies: T023, T020.
- [X] T027 [US1] Generate/review AddAthleteProfiles under src/Pace.Infrastructure/Persistence/Migrations/ after 20261122235451_AddIdentity, using Infrastructure as both project and startup-project. Include all named checks/unique indexes/restricted owner FK from data-model.md, unconstrained numeric (no silent typmod rounding), nonempty ids/timestamp checks; preserve historical migrations/Identity/PostGIS, add no seed data and never migrate on API startup. Run the fresh/upgrade tests against disposable databases only. Dependencies: T026.
- [X] T028 [US1] Add src/Pace.Infrastructure/Athletes/EfAthleteRepository.cs create/lookup/availability paths using existing IDbContextFactory<PaceDbContext> and operation-local contexts. One SaveChanges atomic insert; after either known23505 dispose the failed context and recheck the owner in a fresh context. Existing owner wins as athlete_already_exists; otherwise translate ux_athletes_username→username_already_taken. Unknown constraints remain unexpected. Unknown faults remain500; recognized transient Npgsql/EF wrapper returns service_unavailable; never query Identity sets, retry under another owner/name or reuse a failed context. Dependencies: T024, T027, T019.
- [X] T029 [US1] Implement src/Pace.Application/Athletes/CreateAthlete/CreateAthleteHandler.cs: resolve active owner, validate, check existing owner profile before username, build aggregate with TimeProvider UTC, persist through the port and map saved DTO. Register TimeProvider.System/handler in src/Pace.Application/DependencyInjection.cs and repository in src/Pace.Infrastructure/DependencyInjection.cs with scoped lifetimes and no new context/provider configuration. Dependencies: T025, T028, T009.
- [X] T030 [US1] Add src/Pace.Api/Contracts/Athletes/CreateAthleteRequest.cs, AthleteResponse.cs, OptionalField.cs and OptionalFieldJsonConverter.cs with strict names/unknown+duplicate member rejection; implement the presence wrapper now for the actual omitted-versus-null create preference requirement; distinguish omitted/null unit and let unknown unit strings reach422. Map public fields explicitly, return null measurements and UTC strings, omit internal Version/IdentityId. Keep converters API-local; malformed types/body remain400 and wrong content type415. Dependencies: T029.
- [X] T031 [US1] Add src/Pace.Api/Athletes/AthleteRevisionCodec.cs (output) and AthleteResultMapper.cs for strong canonical quoted athlete-<lowercase Guid N> ETag, 201 Location /api/v1/athletes/me and successful Cache-Control no-store; expose no owner/measurements in token. Failures delegate to the existing result mapper/responder before any response body/content type is written. Dependencies: T030, T015.
- [X] T032 [US1] Add POST /api/v1/athletes in src/Pace.Api/Endpoints/AthleteEndpoints.cs and register its route/DI composition in src/Pace.Api/Program.cs; require athletes.self, invoke CreateAthlete handler and explicit success mapper, no claims/DbContext/business rules in endpoint. Publish its success/error metadata and keep existing health/Identity endpoints unchanged. Dependencies: T031, T010.
- [X] T033 [US1] Extend src/Pace.Api/RateLimiting/RateLimitingConfiguration.cs and AthleteEndpoints.cs with configurable positive athletes.create limit60/minute, zero queue and existing issuer+subject partition/rejection writer. Preserve Identity and health behavior; do not change provider scopes or add distributed infrastructure. Dependencies: T032.

## Phase 6: User Story 2 — View my profile (P1)

**Goal**: Expose a read-only owner lookup and its current opaque revision.

**Independent test / checkpoint**: A02/A08 pass on an independent host/request; no profile/identity creation, time or version changes during GET. Together with creation/security/errors this is the recommended minimal usable increment.

- [X] T034 [US2] Add tests/Pace.UnitTests/Athletes/GetCurrentAthleteHandlerTests.cs and tests/Pace.IntegrationTests/Athletes/GetCurrentAthleteEndpointTests.cs for existing/absent profile, exact response/ETag/null/time/cache contract, two owners, no implicit creation and persistence across a fresh host/request. Verify read-only version/timestamps/counts and Identity displayName independence. Dependencies: T032. Acceptance: A02, A08.
- [X] T035 [US2] Add src/Pace.Application/Athletes/GetCurrentAthlete/GetCurrentAthleteQuery.cs, GetCurrentAthleteHandler.cs and its DI registration in src/Pace.Application/DependencyInjection.cs; resolve eligible owner then repository lookup, return DTO or athlete_not_found without mutation. Propagate existing identity failures and cancellation. Dependencies: T034, T028.
- [X] T036 [US2] Add GET /api/v1/athletes/me in src/Pace.Api/Endpoints/AthleteEndpoints.cs and athletes.read120/minute policy in src/Pace.Api/RateLimiting/RateLimitingConfiguration.cs; map200 JSON/ETag/no-store or shared errors. No public profile-by-id/search or conditional-GET304 implementation; keep write-free query semantics. Dependencies: T035, T033.

## Phase 7: User Story 3 — Update selected fields safely (P2)

**Goal**: Apply atomic partial changes with explicit clearing, exact revision checks and no-op preservation.

**Independent test / checkpoint**: A09–A16 pass with real PostgreSQL; stale and invalid requests never mutate state, and competing state changes cannot overwrite each other.

- [X] T037 [P] [US3] Add tests/Pace.IntegrationTests/Athletes/AthletePatchBindingTests.cs for omitted/null/value fields, duplicate/unknown/id/identityId/version properties, root null/nonobject, missing/malformed body, wrong JSON types/content type, explicit null unit and empty object. Assert expected400/415 versus semantic422 and no persistence writes. Dependencies: T036. Acceptance: A10, A11.
- [X] T038 [P] [US3] Add tests/Pace.IntegrationTests/Athletes/AthleteRevisionContractTests.cs for absent428, empty/malformed/list/wildcard400, valid weak/unknown/case-changed/stale tag412 and exact-current success; verify opaque ordinal matching, no permissive Guid aliases or bypass. Test a foreign owner ETag cannot choose another profile. Dependencies: T036. Acceptance: A12, A13.
- [X] T039 [P] [US3] Add tests/Pace.UnitTests/Athletes/UpdateAthleteHandlerTests.cs and AthleteUpdateTests.cs for complete-candidate validation before assignment, unchanged omitted fields, explicit measurement clearing, required-null rejection, immutable id/owner/creation, one version/time advancement per actual multi-field change, no-op stability and cancellation. Dependencies: T036.
- [X] T040 [P] [US3] Add tests/Pace.IntegrationTests/Athletes/AthleteUpdateConcurrencyTests.cs and AthleteNoOpTests.cs for two changed updates with one ETag (one200/one412), competing renames (one200/one409), unchanged loser state/version/time and no-op final owner/version check with no UPDATE. Use barriers/fresh contexts and two hosts, no blind retry/time sleeps. Dependencies: T004, T036. Acceptance: A14, A15, A16.
- [X] T041 [P] [US3] Add tests/Pace.IntegrationTests/Athletes/UpdateAthleteEndpointTests.cs for valid subsets/clearing/full response/new ETag, no partial writes after field/username/revision failures and identity displayName untouched. Add tests/Pace.IntegrationTests/Athletes/AthleteFailurePrecedenceTests.cs for the documented binding/eligibility/profile/validation/revision ordering. Dependencies: T036. Acceptance: A09, A29.
- [X] T042 [US3] Extend the existing src/Pace.Api/Contracts/Athletes/OptionalField.cs and OptionalFieldJsonConverter.cs and add UpdateAthleteRequest.cs for the patch contract. Track specified-null via explicit null handling, reject duplicates/unknown names locally, preserve scalar decimal representation and map to Application FieldChange<T>. Reuse the same presence semantics for create preference without global JSON changes; do not add JSON Patch. Dependencies: T037, T005.
- [X] T043 [US3] Complete src/Pace.Api/Athletes/AthleteRevisionCodec.cs input parsing with framework entity-tag parsers and plain RevisionCondition. Require exactly one tag: absentMissing, present empty/malformed/list/wildcardInvalid; weak/noncanonical/unknown well-formed tagNonMatching; canonical Exact supplies expected Guid without permissive textual aliases. Do not emit an HTTP failure before application eligibility/profile/field-precedence checks. Dependencies: T038, T005.
- [X] T044 [US3] Extend src/Pace.Domain/Athletes/Athlete.cs with one ApplyProfileChanges complete-candidate operation, sharing existing value-object invariants. Validate all new values before assignment; advance UpdatedAtUtc/Version once only on actual change, otherwise retain original values. Domain receives plain complete values, never Application FieldChange/HTTP/JSON types. Dependencies: T039, T023.
- [X] T045 [US3] Add src/Pace.Application/Athletes/UpdateAthlete/UpdateAthleteCommand.cs and UpdateAthleteValidator.cs for transport-free field/revision input. Validate only specified fields; optional-null clears, required-null/unit-null/unknown unit and empty patch yield422 validation_error with safe grouped fields. Reuse domain rules and preserve original decimal scale; no DbContext access in validation. Dependencies: T042, T044.
- [X] T046 [US3] Extend src/Pace.Application/Athletes/IAthleteRepository.cs with the planned conditional save/no-op member and implement it together in src/Pace.Infrastructure/Athletes/EfAthleteRepository.cs for conditional state-changing save: attach a detached owner-derived candidate in a fresh context, set Version OriginalValue, modify only editable fields/UpdatedAtUtc/Version, never owner/id/creation. Map actual DbUpdateConcurrencyException to athlete_concurrency_conflict412 through its application category; preserve exact named username409/transient503 handling and do not reload/replay or enable retries. Dependencies: T040, T028, T044.
- [X] T047 [US3] Implement the no-op branch in src/Pace.Infrastructure/Athletes/EfAthleteRepository.cs: short READ COMMITTED transaction with parameterized owner+expected-version SELECT FOR UPDATE, return unchanged snapshot without UPDATE; no matching row yields precondition-failed. Verify query/lock behavior only through test capture, never production SQL/body logging. Dependencies: T046.
- [X] T048 [US3] Implement src/Pace.Application/Athletes/UpdateAthlete/UpdateAthleteHandler.cs and DI registration in src/Pace.Application/DependencyInjection.cs: resolve owner, load profile, validate supplied fields, evaluate revision, check changed canonical username excluding own id, build atomic candidate and invoke changed/no-op repository path. Missing profile404 precedes revision; invalid fields422 precede missing428/invalid400/stale412; errors and cancellation never publish an uncommitted candidate. Dependencies: T045, T043, T047.
- [X] T049 [US3] Add PATCH /api/v1/athletes/me to src/Pace.Api/Endpoints/AthleteEndpoints.cs and athletes.update60/minute policy in src/Pace.Api/RateLimiting/RateLimitingConfiguration.cs. Require athletes.self, map body/header states into the command, return200 full private profile/new-or-same ETag/no-store and route all errors centrally; no endpoint uniqueness/version/business decisions. Dependencies: T048.

## Phase 8: Polish & Cross-Cutting Concerns

**Goal**: Verify the complete private surface, prior compatibility, contract documentation and review/deployment evidence.

**Independent test / checkpoint**: All A01–A30 scenarios have recorded actual tests/evidence; scope, proposed ADR status and release prerequisites are reported honestly.

- [X] T050 Complete actual POST/GET/PATCH cases in tests/Pace.IntegrationTests/Athletes/AthleteAuthorizationTests.cs and AthletePrivacyTests.cs: missing/invalid token401/challenge, disabled403, unregistered409, active users without Identity scopes allowed, forged ownership rejected and foreign profile data never disclosed. Repeat private-sentinel log/trace assertions on validation, unexpected and persistence paths. Dependencies: T049, T007, T012. Acceptance: A17, A18, A19, A20, A23.
- [X] T051 [P] Add tests/Pace.IntegrationTests/Athletes/AthleteInfrastructureFailureTests.cs and AthleteRateLimitTests.cs for exact named constraints versus unrelated faults500, real transient/refused PostgreSQL/known EF wrapper503, managed413, unsupported415, 429 lease-derived Retry-After, method405/Allow and unchanged health/Identity limits. Validate positive athlete policy settings without adding a provider dependency. Dependencies: T049, T033. Acceptance: A21, A22, A25.
- [X] T052 Extend src/Pace.Api/Authentication/OpenApiSecurity.cs and metadata in AthleteEndpoints.cs so actual OpenAPI matches specs/003-athlete-profile/contracts/openapi.yaml: three operations, Bearer user trust, no new OAuth scopes, create201/Location, successETag/no-store, precise request/null/field/revision schemas and all documented error/header outcomes. No internal Version/IdentityId or test-only route in public schemas. Dependencies: T049.
- [X] T053 Add tests/Pace.IntegrationTests/Athletes/AthleteOpenApiContractTests.cs comparing generated public paths/methods/request+response schemas/security/error codes/header docs to specs/003-athlete-profile/contracts/openapi.yaml and behavior.md; assert only private-current profile access, no conditional-GET feature and no production fault route. Re-run shared writer/started-response regression cases. Dependencies: T052, T011. Acceptance: A24, A28.
- [X] T054 Update docs/architecture.md, docs/database-migrations.md, docs/environment-variables.md and README.md with Identity resolver ownership, typed partial updates, revision/error policies, precision checks and rate limits. Document explicit additive migration application via Infrastructure, deployment order, rollback retaining data and existing retention/TLS/backup release prerequisites; do not create public/admin/history workflows. Dependencies: T053.
- [X] T055 Compare docs/adr/0004-athlete-profile-consistency.md with actual implementation; record real review/decision state and affected specs in its review section and docs/adr/README.md. Preserve all prior ADR states, do not fabricate maintainer acceptance, and report any pending review separately from completed code/tests. Dependencies: T054.
- [X] T056 Run full restore, Release build and all Debug suites via Pace.sln; execute specs/003-athlete-profile/quickstart.md against disposable local infrastructure, inspect idempotent migration SQL/model changes and verify every A01–A30/FR001–FR025 acceptance. Record actual commands/results, query/index observations and remaining review/release prerequisites in quickstart.md; check tasks only with evidence and never apply production migrations or deploy from this task. Dependencies: T050, T051, T053, T054, T055. Acceptance: A30.

## Dependencies & Execution Order

```mermaid
graph LR
    Setup --> Foundation
    Foundation --> US4[US4 P1: private owner boundary]
    Foundation --> US5[US5 P1: shared error delta]
    US4 --> US1[US1 P1: create profile]
    US5 --> US1
    US1 --> US2[US2 P1: read current profile]
    US2 --> US3[US3 P2: atomic partial update]
    US3 --> Full[Full security/error/contract regressions]
    Full --> Evidence[Documentation and actual verification evidence]
```

- Phase 1: Setup — Preserve the existing foundation: T001–T002.
- Phase 2: Foundational — Test fixtures and shared plain contracts: T003–T005.
- Phase 3: User Story 4 — Protect my data (P1, required foundation): T006–T010.
- Phase 4: User Story 5 — Consistent profile errors (P1, required foundation): T011–T015.
- Phase 5: User Story 1 — Create my athlete profile (P1): T016–T033.
- Phase 6: User Story 2 — View my profile (P1): T034–T036.
- Phase 7: User Story 3 — Update selected fields safely (P2): T037–T049.
- Phase 8: Polish & Cross-Cutting Concerns: T050–T056.

No operation ships while waiting for a later security/error phase: US4/US5 shared enforcement is a dependency of create and all subsequent operations. Their isolated checkpoint proves the contract; final tasks verify it on every concrete route. US1 storage/output tests do not depend on a production GET; US2 can be tested with database-seeded profiles, though default execution follows create first. US3 requires the current-profile revision contract and the already-proven ownership/error foundation.

Within each story: tests → concrete model/ports → validation/service → storage → endpoint/composition → acceptance. Context factory/provider setup remains the existing one. Multiple tasks modifying the same domain aggregate, EfAthleteRepository, DI, codec or endpoint file are strictly ordered, including the no-op path after changed-save behavior.

## Parallel examples by story

- **US4**: T006, T007, T008. These tasks use separate files after their individual prerequisites; coordinate shared test data/fixtures before execution.
- **US5**: T011, T012. These tasks use separate files after their individual prerequisites; coordinate shared test data/fixtures before execution.
- **US1**: T016, T017, T018, T019, T020. These tasks use separate files after their individual prerequisites; coordinate shared test data/fixtures before execution.
- **US2**: T034. Split unit and integration test authoring inside the task only after agreeing its DTO/port contract; avoid shared fixture changes.
- **US3**: T037, T038, T039, T040, T041. These tasks use separate files after their individual prerequisites; coordinate shared test data/fixtures before execution.

After stable contracts, independent Username/DisplayName work and PhysicalMeasurements/DistanceUnit work may proceed concurrently. Do not overlap aggregate edits or EF configuration/composition. Infrastructure-failure/rate tests can be authored separately from OpenAPI metadata work once all routes exist. Parallel test execution uses separate contexts/isolated owners; race barriers deliberately coordinate only their own scenario.

## Acceptance traceability

| Scenario | Tasks responsible |
| --- | --- |
| A01 | T018 |
| A02 | T034 |
| A03 | T018 |
| A04 | T018 |
| A05 | T018 |
| A06 | T019 |
| A07 | T019 |
| A08 | T034 |
| A09 | T041 |
| A10 | T037 |
| A11 | T037 |
| A12 | T038 |
| A13 | T038 |
| A14 | T040 |
| A15 | T040 |
| A16 | T040 |
| A17 | T050 |
| A18 | T007, T050 |
| A19 | T007, T050 |
| A20 | T007, T050 |
| A21 | T051 |
| A22 | T051 |
| A23 | T012, T050 |
| A24 | T011, T053 |
| A25 | T051 |
| A26 | T020 |
| A27 | T020 |
| A28 | T053 |
| A29 | T041 |
| A30 | T008, T056 |

The matrix above maps all thirty existing scenarios; task descriptions add domain/adapter/unit checks without changing their outcomes. FR001–FR003/FR021 are covered by owner/privacy tasks; FR004–FR009/FR015–FR016 by create/domain/constraint tasks; FR010 by read/DTO tasks; FR011–FR014 by patch/revision/no-op tasks; FR017–FR020 by central error tasks; FR022 by contract tests; FR023–FR025 by regression/migration/architecture/final evidence. Success criteria SC001–SC010 must be checked against actual results, not checkbox count alone.

## Implementation Strategy

1. Preserve the baseline and prepare fixtures/contracts; deliver US4/US5 enforcement first.
2. Deliver US1 as the first independently testable business slice (creation, stable ownership, real uniqueness, private output and shared errors).
3. Add US2 for the recommended usable MVP: create + current read, with US4 privacy and US5 errors mandatory throughout. No patch/public lookup is required for this milestone.
4. Add US3 partial edit/clear/preconditions/conditional persistence. One patch changes Version once; no-op and failed requests preserve state/time/version.
5. Complete full-route privacy, errors, OpenAPI, docs, real review status and all regression evidence. No production deployment or destructive rollback is implied. Separate any pending maintainer/release decision from verified code; do not invent approvals or request credentials unnecessarily.

## Task count and format review

56 tasks total: shared 12, US4 5, US5 5, US1 18, US2 3, US3 13. 18 tasks marked [P]. All IDs are sequential; checkboxes now track verified implementation, every story-phase task carries its source US label, and all tasks include concrete file paths. See quickstart.md for executed commands and test evidence; checkbox count alone does not establish acceptance.

## Execution notes — 2026-11-30

Tests were consolidated by observable contract rather than creating a file per planned rule: Username/DisplayName/PhysicalMeasurements/DistanceUnit/creation coverage is in `tests/Pace.UnitTests/Athletes/AthleteValueTests.cs`; binding and revision matrices are in `tests/Pace.IntegrationTests/Athletes/UpdateAthleteEndpointTests.cs`; HTTP content-type/body-limit/foreign-revision checks are in `AthleteTransportTests.cs`. These satisfy the same T016/T017/T037/T038 responsibilities without placeholder duplicate classes. Test-only decorators gate actual repository insert/save calls across two hosts; no production race hooks exist.

`AthleteRequestBody.cs` was added to enforce media type before deserialization through per-contract BindAsync. This avoids the after-binding ordering limitation of endpoint filters; it does not add middleware or change Identity binding. `TestRequestBody.cs` aligns TestServer request-body detection and its pipe for empty-header/managed413 tests. Proposed ADR review status remains pending maintainer acceptance; T055 records that actual status rather than inventing approval.
