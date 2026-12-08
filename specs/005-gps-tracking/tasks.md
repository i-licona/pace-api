---
description: "Executable implementation tasks for SPEC-005 GPS Tracking & Offline Synchronization"
---

# Tasks: SPEC-005 — GPS Tracking & Offline Synchronization

**Date**: 2026-12-04
**Input**: `specs/005-gps-tracking/{spec.md,plan.md,research.md,data-model.md,sequences.md,testing-strategy.md,quickstart.md,contracts/openapi.yaml,contracts/behavior.md}` and `.specify/memory/constitution.md`.
**Prerequisites**: Approved Q1=A/Q2=A; preserve the implemented SPEC001–004 solution, existing five migrations and dependency pins. No new package/project, Activity lifecycle change, GPS processing metric, worker, automatic migration or live deployment.
**Tests**: Mandatory under FR-039/SC-014 and the constitution. Acceptance scenario IDs **T01–T40** refer to `testing-strategy.md`; implementation task IDs **T001 onward** below are distinct. Write meaningful failing tests before the corresponding implementation; a test-writing task is complete when the missing behavior fails, while its phase checkpoint requires green tests. Do not use passing stubs, fake authentication or EF InMemory for persistence proofs.
**Organization**: Setup → blocking foundation → six user stories → final verification. Task boxes reflect validated implementation progress. Every implementation task includes focused test execution; final tasks run full regression once after focused checks pass.

## Format and execution rules

`- [ ] Tnnn [P?] [USn?] Action with repository-relative file paths`.

`[P]` permits concurrent editing only after stated prerequisites, and only for disjoint files. It does not authorize parallel use of a DbContext, fixture, migration snapshot, shared DI file, Program.cs, central error writer or build output. Execute unmarked tasks in order within a phase. Referenced new source/test paths are intended output files; migration timestamps come from EF tooling. All filesystem tool operations resolve these paths against the absolute repository root.

Every exposed route already requires current actor admission, owned Activity access, no-store, bounded input, centralized errors and durable atomic replay. US3/US5 deepen verification; they do not defer these protections. A rejected first write rolls back even its provisional root and reserves no key. No raw GPS, request body, token, query, connection string or unexpected exception may enter diagnostics at any phase.

## Phase 1: Setup

Record a fresh baseline and reusable verification infrastructure. Do not recreate the solution or initialize Git.

- [X] T001 Inspect `Pace.sln`, `Directory.Packages.props`, `global.json`, `specs/005-gps-tracking/quickstart.md` and the five existing migration sources/designers; record baseline restore, Release build and full Debug test results in `specs/005-gps-tracking/implementation-evidence.md`. The historical 316-pass result is not current evidence; record actual commands/counts and Docker prerequisites.

- [X] T002 Extend `tests/Pace.IntegrationTests/Infrastructure/TrackingTestData.cs`, `TrackingRaceGate.cs` and `TrackingFaultInterceptor.cs` using existing signed-OIDC/PostGIS factories, real started/finished owned activities, deterministic barriers and before/after ACTUAL commit hooks. Add independent-host helpers, SQL capture and read-snapshot barriers; no sleeps, production test endpoints or hardcoded success.

## Phase 2: Foundational — blocks every story

Implement shared boundary/error/security prerequisites before starting US1. Introduce real contracts and adapters; no NotImplementedException methods or invented successful receipts.

- [X] T003 [P] Write boundary tests in `tests/Pace.ArchitectureTests/TrackingBoundaryTests.cs`: inner layers exclude ASP.NET/ProblemDetails/EF/NTS/JSON/JWT, Tracking cannot query private Activities/Identity/Athletes sets or update Activity, and approved public Activities access/scoped context is allowed. Preserve project-reference and no-handler-to-handler rules. Covers T40.

- [X] T004 Write adapter/error tests in `tests/Pace.IntegrationTests/Tracking/TrackingFoundationTests.cs` and `TrackingProblemDetailsTests.cs`: owned Activity adapter tested in a test-owned real transaction bound to TrackingOperationContext (no unfinished Tracking executor dependency), FOR SHARE blocks ordinary lifecycle UPDATE, cancellation/disposal, nested/concurrent scope rejection; typed details normalize before Forbid/write, existing null-detail behavior/WWW-Authenticate/Allow/Retry-After and one-body handling remain. Covers T17,T36.

- [X] T005 Define plain ports/snapshots in `src/Pace.Application/Activities/IActivityTrackingAccess.cs`, `ActivityTrackingSnapshot.cs`, `src/Pace.Application/Tracking/ITrackWriteExecutor.cs`, `ITrackWriteRepository.cs`, `ITrackReadExecutor.cs`, `ITrackReadRepository.cs` and `TrackingContracts.cs`. Separate write callback/result, canonical recovery evidence and read DTOs; owned snapshots expose only IDs, eligibility, bounds and internal revision. No IQueryable/framework types, generic repository or handler calls.

- [X] T006 Implement `src/Pace.Infrastructure/Persistence/TrackingOperationContext.cs` and `src/Pace.Infrastructure/Activities/EfActivityTrackingAccess.cs`: constructor-injected scoped context binding, owner-filtered FOR SHARE for write access, nonlocking owned projection for reads; reject nested/concurrent use and clear binding on all exits. Guard and Tracking work share one context/connection/transaction; FOR KEY SHARE or separate-connection leases are invalid. Never change Activity Version/status.

- [X] T007 Extend `src/Pace.Application/Common/ApplicationError.cs` with default-null plain `ApplicationErrorDetails`; add `src/Pace.Application/Tracking/TrackIncompleteDetails.cs` with only bounded positive ordered integer ranges, truncation and actual/expected counts. Preserve existing constructors/ErrorKind taxonomy. Implement `src/Pace.Api/ErrorHandling/ProblemExtensionMapper.cs` exact-type plus track_incomplete409 allowlist, cap100/range/count validation and malformed-pair normalization to internal_error500 BEFORE response/Forbid effects; reuse it from `ApplicationResultMapper.cs` and `ApiProblemResponder.cs`, keeping IProblemDetailsService as the only writer.

- [X] T008 Add `src/Pace.Application/Tracking/TrackingErrors.cs` and extend `src/Pace.Api/ErrorHandling/ErrorCatalog.cs` with contract mappings: invalid_gps_coordinates/invalid_gps_timestamp/invalid_track_batch422; track_batch_too_large413; track_batch_conflict/track_point_conflict/track_upload_already_completed/track_incomplete/track_concurrency_conflict409. Preserve existing shared codes/status/type, grouped validation, started/aborted guards and relevant headers; no second middleware/writer.

- [X] T009 Implement validated `src/Pace.Api/Tracking/TrackingOptions.cs` and `TrackingConfiguration.cs`, plain Application policy and additive settings in `src/Pace.Api/RateLimiting/RateLimitingConfiguration.cs`: MaxBatchPoints100 within1–100, RequestBodyLimitBytes262144 within1024–1048576, MaxMissingRanges100 within1–100, WriteLockTimeoutSeconds5 within1–30; tracking.mutation600 and tracking.read120 per existing60s issuer+subject window/zero queue. Reuse actor/JWT admission and tracking.self policy in `src/Pace.Api/Authentication/JwtBearerConfiguration.cs`; no new OIDC scope/trust or implicit registration.

**Checkpoint**: Foundation adapter/error tests pass using a test-owned real transaction; full executor lifetime/commit proof is US1 T021/T025. Owner admission and shared error machinery are available before any Tracking endpoint. Schema/receipt/write implementation follows in US1, not a placeholder executor.

## Phase 3: US1 — Upload my recorded GPS observations (P1; MVP)

Accept private bounded atomic GPS batches with Q1, durable receipt recognition and incremental gaps from the first delivery.

**Independent test**: An owned 1–100-point batch survives reload with exact coordinates; 2 old+3 new acknowledges5/inserts3, any invalid/conflicting entry persists nothing, and Activity remains unchanged.

### Tests first

- [X] T010 [P] [US1] Write `tests/Pace.UnitTests/Tracking/TrackPointTests.cs` and `TrackBatchTests.cs` for finite coordinate/optional metadata, signed zero, all typed canonical fields, sorted unique positive sequences, UTC microsecond precision and boundary/neighbor chronology; whole-candidate rejection has no mutation. Also write Application handler tests in `tests/Pace.UnitTests/Tracking/UploadTrackBatchHandlerTests.cs` for admission/receipt/new-rule ordering, cancellation and no-save/no-key failures. Covers T04–T07,T09,T12,T14–T15.

- [X] T011 [P] [US1] Write `tests/Pace.IntegrationTests/Tracking/UploadTrackBatchTests.cs` and `TrackSpatialPersistenceTests.cs` for real JWT/ownership, strict binding, byte/point bounds, NTS axis/precision round-trip, all-or-nothing rollback, canonical replay, Q1/all-overlap and original provenance. Include basic simultaneous identical submit, eligibility lock and real-commit/restart proof before exposing the endpoint. Covers T01–T07,T09–T12,T16–T20,T39.

### Implementation

- [X] T012 [US1] Implement `src/Pace.Domain/Tracking/GeoCoordinate.cs`, `TrackPoint.cs` and `TrackBatch.cs`. Preserve model constraints verbatim: "finite latitude[-90,90], longitude[-180,180]", "Signed zero canonicalizes to0; no coordinate rounding", "1–100 unique sequence-keyed point tuples sorted for semantic comparison", "Null/omitted optional values are equivalent". Immutable raw values; finite optional altitude (negative allowed), accuracy/speed>=0, heading0<=value<360; no HTTP/NTS or calculated metric.

- [X] T013 [US1] Implement `src/Pace.Domain/Tracking/MissingSequenceRange.cs`, `TrackActivityBounds.cs`, `TrackChangeSet.cs` and small `TrackUpload.cs`: "immutable positive inclusive from/to, from<=to", "Sequence arithmetic is checked at long.MaxValue"; Receiving/Completed root has no route/gap-history collection. Validate bounded candidate/existing/neighbors/touched gaps before producing changes, maintain unique count/highest and maximal disjoint missing intervals, allow equal timestamps, enforce new start−5s/known finish+5s/reception+5min without age cutoff. Old identical facts bypass new-point time checks.

- [X] T014 [US1] Create `src/Pace.Infrastructure/Tracking/Persistence/TrackUploadRow.cs` and `src/Pace.Infrastructure/Persistence/Configurations/Tracking/TrackUploadConfiguration.cs` for `tracking.track_uploads`. Verbatim field constraints: `activity_id` (uuid): "Nonempty PK pk_track_uploads; approved activity ID; no cross-module navigation/FK"; `status` (varchar(9)): "Exactly Receiving or Completed"; `received_point_count` (bigint): ">=0; number of unique persisted points, not memberships/ack counts"; `highest_received_sequence` (bigint): ">=0;0 iff point count0; >=received_point_count"; `last_received_at_utc` (timestamptz nullable): "Null iff no accepted point batches; actual latest new accepted batch reception, including all-identical new batches; exact replay never updates it"; `created_at_utc` (timestamptz): "First successful Tracking mutation reception; reads do not create a row"; `version` (uuid): "Nonempty application-generated Guid; IsConcurrencyToken/ValueGeneratedNever; changes once per new accepted batch/completion, never replay/read"; `completed_at_utc` (timestamptz nullable): "Present iff Completed; original accepted completion time"; `completion_operation_id` (uuid nullable): "Nonempty iff Completed; one accepted completion identity for this activity"; `expected_point_count` (bigint nullable): "Present iff Completed,>=0; equals accepted manifest last and received count"; `last_sequence_number` (bigint nullable): "Present iff Completed; equals expected count/highest;0 for empty"; `completion_semantic_version` (smallint nullable): "1 iff Completed, null while Receiving"; `completion_outcome_version` (smallint nullable): "1 iff Completed; unknown version fails safe500, never guessed success"; `final_started_at_utc` (timestamptz nullable): "Present iff Completed; immutable authorized activity start snapshot"; `final_finished_at_utc` (timestamptz nullable): "Present iff Completed; >=final start; acquired from Processing activity under guard"; `final_tolerance_seconds` (integer nullable): "5 iff Completed; frozen contextual classification policy". Pair ALL completion fields; named checks id_version/status/counts/reception/completion; no monotonic server-clock check or cross-table invariant claim.

- [X] T015 [US1] Create `src/Pace.Infrastructure/Tracking/Persistence/TrackBatchRow.cs` and `src/Pace.Infrastructure/Persistence/Configurations/Tracking/TrackBatchConfiguration.cs` for `tracking.track_batches`. Verbatim field constraints: `activity_id, batch_id` (uuid,uuid): "Nonempty composite PK pk_track_batches; activity_id restricted FK to upload"; `point_count` (integer): "1–100; number of recognized unique entries in this batch, including identical old observations"; `first_sequence_number` (bigint): ">0; minimum recognized sequence"; `last_sequence_number` (bigint): ">=first; maximum, not a continuity claim"; `received_at_utc` (timestamptz): "First accepted batch reception; immutable"; `semantic_contract_version` (smallint): "1; retained typed point-tuple comparison"; `outcome_contract_version` (smallint): "1; retained acknowledgement decoder"; `status` (varchar(8)): "Exactly Accepted; no processing-job state". Named ids/count_range/versions_status checks; decoder must verify version/count/min/max against <=100 memberships before reconstructing an ack.

- [X] T016 [US1] Create `src/Pace.Infrastructure/Tracking/Persistence/TrackPointRow.cs` and `src/Pace.Infrastructure/Persistence/Configurations/Tracking/TrackPointConfiguration.cs` for `tracking.track_points`. Verbatim field constraints: `activity_id, sequence_number` (uuid,bigint): "PK pk_track_points; activity nonempty, sequence>0; activity restricted FK to upload"; `location` (geometry(Point,4326)): "Required2D nonempty Point; X=longitude/Y=latitude; geographic coordinate bounds/finite values"; `altitude_meters` (double precision nullable): "Finite if supplied; negative altitude allowed"; `accuracy_meters` (double precision nullable): "Finite,>=0 if supplied; low quality not automatically discarded"; `speed_meters_per_second` (double precision nullable): "Finite,>=0 if supplied; not authoritative running speed"; `heading_degrees` (double precision nullable): "Finite,0<=value<360 if supplied"; `recorded_at_utc` (timestamptz): "Immutable normalized client observation, accepted microsecond precision"; `received_at_utc` (timestamptz): "Immutable first accepted server reception; not substituted for observation"; `first_batch_id` (uuid): "Nonempty immutable provenance; restricted composite FK(activity_id,first_batch_id)→track_batches". Named id_sequence/location/metadata checks explicitly reject NaN/infinities; restricted first-batch composite FK, no raw point UPDATE, GiST/time index or precision rounding. NTS exists only in Infrastructure.

- [X] T017 [US1] Create `src/Pace.Infrastructure/Tracking/Persistence/TrackBatchPointRow.cs` and `src/Pace.Infrastructure/Persistence/Configurations/Tracking/TrackBatchPointConfiguration.cs` for `tracking.track_batch_points`. Verbatim field constraints: `activity_id,batch_id,sequence_number` (uuid,uuid,bigint): "Composite PK pk_track_batch_points; positive sequence/nonempty IDs". Restricted composite FKs to batches and points; multiple batches recognize the same immutable observation, without changing first provenance.

- [X] T018 [US1] Create `src/Pace.Infrastructure/Tracking/Persistence/TrackMissingRangeRow.cs` and `src/Pace.Infrastructure/Persistence/Configurations/Tracking/TrackMissingRangeConfiguration.cs` for `tracking.track_missing_ranges`. Verbatim field constraints: `activity_id,from_sequence` (uuid,bigint): "PK pk_track_missing_ranges; restricted FK upload; nonempty activity,from>=1"; `to_sequence` (bigint): ">=from; inclusive,<=upload highest under committed application invariant". Named bounds check and restricted upload FK; maximal/disjoint agreement is serialized Domain logic, not a claimed cross-row CHECK or per-number storage.

- [X] T019 [US1] Add Tracking sets/configuration to `src/Pace.Infrastructure/Persistence/PaceDbContext.cs`; generate exactly one tool-timestamped `AddGpsTracking` migration/source/designer under `src/Pace.Infrastructure/Persistence/Migrations/` and update `PaceDbContextModelSnapshot.cs`. Reuse existing PostGIS/provider; create only five Tracking tables/named keys/checks/restricted INTERNAL FKs/B-tree prefixes. Do not edit five historical migrations, Activity indexes/schema or add cross-module FKs. Review generated incremental/idempotent SQL before test application.

- [X] T020 [US1] Implement `src/Pace.Infrastructure/Tracking/Persistence/TrackReceiptDecoder.cs` and `src/Pace.Infrastructure/Tracking/EfTrackWriteRepository.cs`: immutable header+membership typed comparisons (all8 fields, not hash-only/GPS JSON), <=100 exact positions, <=200 indexed predecessor/successor results and <=100 nearest touched gaps via parameterized set queries; no per-point network loop or route scan. LockOrCreateAsync registers canonical evidence BEFORE Tracking SQL, INSERT ON CONFLICT DO NOTHING then fresh FOR UPDATE; stage point/header/membership/gap/root changes only. Q1 counts all recognized members, inserts only new points and keeps original reception/provenance.

- [X] T021 [US1] Implement `src/Pace.Infrastructure/Tracking/EfTrackWriteExecutor.cs`: operation-local READ COMMITTED context, SET LOCAL lock timeout, Activity FOR SHARE then upload FOR UPDATE then child writes. Owner guard precedes semantic callback; exact receipt precedes new-state/configured soft-limit/time checks. One SaveChanges for staged writes and commit before success; error results roll back provisional roots. Dispose/clear failed context BEFORE fresh owned receipt recovery, propagate cancellation and never secretly reapply candidates. Implement known Version/55P03/40P01→409, named point-PK different tuple→point409/equal without receipt→concurrency409, impossible receipt/unknown constraints→500, known transient/uncertain acknowledgement→503; no guessed replay without canonical evidence.

- [X] T022 [US1] Implement `src/Pace.Application/Tracking/UploadTrackBatch/UploadTrackBatchCommand.cs`, `UploadTrackBatchValidator.cs` and `UploadTrackBatchHandler.cs`: existing current-athlete resolution then guarded callback/static validation/canonical request registration, accepted receipt lookup before new rules, Domain complete-candidate decisions and one transactional outcome. FluentValidation uses coordinate→timestamp→batch safe-code priority. New acceptance updates root Version/last reception once even when all points overlap; exact replay changes nothing. No handler-to-handler calls.

- [X] T023 [US1] Implement strict bounded upload DTO/binding in `src/Pace.Api/Contracts/Tracking/UploadTrackBatchRequest.cs`, `TrackPointRequest.cs` and `TrackingRequestReader.cs`; unsupported media415, malformed/duplicate/unknown/wrong-shape JSON400, actual bytes including chunked413, Application/Domain semantic422 AFTER the owned Activity guard; only shape/hard transport limits are handled by this reader, with configured new-batch count checked after accepted-receipt lookup; count excess track_batch_too_large413. Preserve explicit offset/microsecond acceptance (seventh fractional zero allowed; nonzero remainder rejected, no rounding); no body logging.

- [X] T024 [US1] Implement upload success DTO in `src/Pace.Api/Contracts/Tracking/TrackBatchResponse.cs`, success-only `src/Pace.Api/Tracking/TrackResultMapper.cs` and POST batch route in `src/Pace.Api/Endpoints/TrackingEndpoints.cs`; exact5 response fields and Idempotency-Replayed/alreadyProcessed agreement, no-store and tracking.mutation. Register real scoped adapters/handlers/context in existing Application/Infrastructure DependencyInjection.cs and API Program.cs. Do not register unimplemented future endpoints.

- [X] T025 [US1] Run US1 unit/integration/foundation/architecture checks and record actual evidence in `specs/005-gps-tracking/implementation-evidence.md`; inspect stored row/member/count/gap/version/provenance after rejection/replay/commit faults and real spatial reload. No route is delivered while basic owner/atomicity/replay protection fails.

**Checkpoint**: US1 safe batch-ingestion MVP passes, including Q1 and durable basic replay. Later stories add feedback/completion/retrieval, not missing integrity protections.

## Phase 4: US2 — Resume synchronization after connectivity returns (P1)

Expose bounded consistent progress and permit missing-subset repair in any arrival order.

**Independent test**: Reverse-upload1–1000, inspect/repair initial/intermediate gaps including >100 ranges, and read an untouched owned run without any Tracking INSERT.

### Tests first

- [X] T026 [P] [US2] Write `tests/Pace.UnitTests/Tracking/MissingSequenceRangeTests.cs` and `tests/Pace.IntegrationTests/Tracking/TrackSynchronizationStatusTests.cs`: reverse/interleaved repair, all-overlap no gap movement, long.MaxValue, >100 ranges/truncation/repeated repair, no-upload logical Receiving0 and same-snapshot count/gaps/reference during concurrent upload/Finish. Covers T08,T13,T21–T22,T35.

### Implementation

- [X] T027 [US2] Implement `src/Pace.Infrastructure/Tracking/EfTrackReadExecutor.cs` and `EfTrackReadRepository.cs` status operations on a single read-only REPEATABLE READ context/transaction, with public Activities owned nonlocking projection. Fetch only root+MaxMissingRanges+1 sorted intervals (hard101); no root creation, route-wide scan, unbounded range list or inter-request snapshot claim.

- [X] T028 [US2] Implement `src/Pace.Application/Tracking/GetTrackSynchronizationStatus/GetTrackSynchronizationStatusQuery.cs`, handler and plain DTOs, plus `src/Pace.Application/Tracking/TrackClassificationReference.cs` (UUID syntax is bound by ASP.NET and absent IDs use the owned guard; this query has no other semantic inputs): no-row logical Receiving/count0/highest0/null timestamps/empty ranges; highest is not declared final length. Reference declares start/finish/tolerance5/isFinal; use frozen completed bounds when present, without scanning points.

- [X] T029 [US2] Add `src/Pace.Api/Contracts/Tracking/TrackSynchronizationStatusResponse.cs` and GET sync-status in `src/Pace.Api/Endpoints/TrackingEndpoints.cs`, register the handler in Application DependencyInjection.cs. Return original8 fields plus classificationReference, no-store, tracking.read and shared result/errors; reject unknown/duplicate query fields safely.

- [X] T030 [US2] Run US2 plus US1 regression and save reverse-upload/repair/read-only SQL/snapshot evidence in `specs/005-gps-tracking/implementation-evidence.md`; include Finish→Processing and restart with another active run unchanged. Validate bounded indexed gap writes already implemented for US1.

**Checkpoint**: Offline progress/repair is independently demonstrable; no completion or point-page endpoint is needed for this story.

## Phase 5: US3 — Retry safely without duplicate or conflicting GPS data (P1)

Prove durable receipt/race/fault semantics beyond the basic safe US1 implementation.

**Independent test**: 20 identical requests create one effect; 20 conflicting sequence writers never acknowledge different facts; explicit retry after actual commit recovers the same receipt on another host.

### Tests first

- [X] T031 [P] [US3] Write `tests/Pace.IntegrationTests/Tracking/TrackBatchConcurrencyTests.cs`: simultaneous first-root identical/disjoint batches,20 conflicting point writes,20 distinct batch IDs recognizing one tuple, Q1 old/new conflict atomicity, deterministic lifecycle terminal race and connection-loss guard behavior. Covers T17–T19.

- [X] T032 [P] [US3] Write `tests/Pace.IntegrationTests/Tracking/TrackReceiptRecoveryTests.cs`: before/after actual commit, cancellation, host restart, changed metadata/sequence/order/offset comparisons, lowered soft-limit replay, corrupt membership/versions, named known versus unrelated constraints and real dependency refusal. Current actor/ownership still required. Covers T07,T10–T12,T20,T31.

### Implementation

- [X] T033 [US3] Verify and correct only observed gaps in `src/Pace.Infrastructure/Tracking/EfTrackWriteExecutor.cs`, `EfTrackWriteRepository.cs` and `Persistence/TrackReceiptDecoder.cs` against the new race/fault tests: fresh owned recovery only after disposal, immutable original acknowledgement, no success synthesis on equal point without accepted receipt, no blind retry/cleanup. Preserve shared operation-local context and no-write replay.

- [X] T034 [US3] Run the deterministic US3 suites repeatedly only where race/fault evidence warrants it; record actual serialized outcomes, no partial rows and independent-host replay in `specs/005-gps-tracking/implementation-evidence.md`. Re-run affected US1/US2 checks and boundary suites.

**Checkpoint**: Idempotence and uncertain-commit recovery are proven with real durable infrastructure, including current authorization on old receipt reads.

## Phase 6: US4 — Verify and finalize the entire route upload (P1)

Finalize an explicit exact/empty manifest independently from Activity processing. Q2 retains old observations and freezes classification context.

**Independent test**: Only owned Processing runs with exact1..N or empty0/0 complete; missing/extra data leaves Receiving and reusable rejected key; completion/insertion race cannot grow a completed dataset.

### Tests first

- [X] T035 [P] [US4] Write `tests/Pace.UnitTests/Tracking/TrackCompletionTests.cs` for exact count/highest/no-gap proof, empty manifest, bounded clipped/trailing feedback and Int64 guards, immutable completion summary and Q2 retained outliers. Also test Application completion orchestration in `tests/Pace.UnitTests/Tracking/CompleteTrackUploadHandlerTests.cs`, including rejected manifest no-save/no-key and exact-replay ordering. Covers T23–T25,T30.

- [X] T036 [P] [US4] Write `tests/Pace.IntegrationTests/Tracking/CompleteTrackUploadTests.cs` and `TrackCompletionConcurrencyTests.cs` for all lifecycle states, missing/extra/mismatch/rejected-key retry, 20 matching completions, batch-versus-completion barriers, before/after real commit and closed-upload historical batch/completion replay. Include Q2 storage/frozen reference assertions; later US6 adds the HTTP point projection assertion. Covers T23–T30.

### Implementation

- [X] T037 [US4] Implement `src/Pace.Domain/Tracking/CompletionManifest.cs` and completion transition in `TrackUpload.cs`: "activity-scoped nonempty operation ID, nonnegative Int64 expected/last, expected=last", "N=0 is explicit empty route; otherwise exact1..N is required". Require Processing through the approved snapshot; whole proof uses received=N/highest=N/no gaps, never only first100 feedback. Freeze original time/manifest/start/finish/tolerance5/Version once; keep old outliers in count and raw facts unchanged.

- [X] T038 [US4] Implement `src/Pace.Application/Tracking/CompleteTrackUpload/CompleteTrackUploadCommand.cs`, validator and handler; extend real repository/decoder/executor completion support in `src/Pace.Infrastructure/Tracking/`. Accepted exact manifest replay precedes new state checks; changed/new identity after closure409. Incomplete returns safe typed capped gaps/count context (including trailing-to-N) without reserving key or mutating root. New observations outside known bounds still reject; never set Activity Completed or enqueue processing.

- [X] T039 [US4] Add strict `src/Pace.Api/Contracts/Tracking/CompleteTrackUploadRequest.cs`, `CompleteTrackUploadResponse.cs` and POST complete in `src/Pace.Api/Endpoints/TrackingEndpoints.cs`; exactly4 frozen summary fields, Idempotency-Replayed, no-store/tracking.mutation and existing single-writer typed track_incomplete409. Register handler in Application DependencyInjection.cs.

- [X] T040 [US4] Run US4/domain/shared error suites and US1–US3 regression; record actual 20-request convergence, both insertion/completion lock orders, real commit faults, empty completion and Q2 preserved facts/frozen reference in `specs/005-gps-tracking/implementation-evidence.md`.

**Checkpoint**: Upload completion is immutable and verified; Activity remains Processing, older Processing synchronization leaves newer active runs unchanged. HTTP point classification is delivered in US6.

## Phase 7: US5 — Keep my exact location private (P1)

Complete cross-operation privacy, abuse-control and diagnostic verification. These controls already apply to earlier delivered routes.

**Independent test**: Anonymous/inactive/unregistered/profile-less/foreign requests disclose no location/progress/receipt, all errors are written once, and exported diagnostics contain no seeded private values.

### Tests first

- [X] T041 [P] [US5] Write `tests/Pace.IntegrationTests/Tracking/TrackingAuthorizationTests.cs` and `TrackingLimitsTests.cs`: every existing route/current-admission/foreign404/replay path; malformed media/body/chunked/point count, invalid configuration, real 600/120 policy partition/backoff, rejected key retriable. Reuse parameterized cases for the fourth route after US6. Covers T01–T04,T36–T37.

- [X] T042 [P] [US5] Write `tests/Pace.IntegrationTests/Tracking/TrackingPrivacyTests.cs`: seeded GPS/token/credential/query/exception sentinels in success/invalid/conflict/fault/replay flows; capture ACTUAL exported logs/spans/metrics, no-store and central one-body/header handling, including wrong typed-detail/code pairs normalized500 before Forbid. Successful owned point responses are permitted to contain requested coordinates. Covers T02,T36,T38.

### Implementation

- [X] T043 [US5] Implement aggregate accepted/rejected/replay/unique-inserted/incomplete/completed counters and ingestion latency in `src/Pace.Application/Tracking/TrackingTelemetry.cs`, instrument handlers and existing safe API tracing where necessary in `src/Pace.Api/Observability/TelemetryExtensions.cs` and `src/Pace.Api/Observability/SafeActivityProcessor.cs`. Labels are bounded operation/outcome only; no activity/batch IDs, coordinates, arrays, tokens, SQL, connection strings or raw exception details. Preserve existing exported-span sanitization and single response ownership.

- [X] T044 [US5] Complete any test-demonstrated security/limit gaps in `src/Pace.Api/Tracking/TrackingConfiguration.cs`, `src/Pace.Api/RateLimiting/RateLimitingConfiguration.cs`, `src/Pace.Api/Endpoints/TrackingEndpoints.cs` and central error adapters; exact replay may bypass new configured soft count checks after receipt, but not current auth, structural hard100 or actual transport body limit. Keep WWW-Authenticate/Retry-After/Allow and no accepted key on rejection.

- [X] T045 [US5] Run US5 suites and existing Identity/Athlete/Activity error/privacy regressions, recording actual exported diagnostic/metric and rate/header evidence in `specs/005-gps-tracking/implementation-evidence.md`. Repeat the four-route matrix after US6 before final acceptance.

**Checkpoint**: Location admission, safe diagnostics and abuse controls are verified for current operations. US6 must reuse these exact protections and extend the matrix.

## Phase 8: US6 — Retrieve my route in acquisition order (P2)

Expose bounded private ordered point pages with durable purpose-isolated cursors and Q2 contextual classifications.

**Independent test**: Traverse1001 stable points once with default100 and limits1/500 across hosts/page-size changes; reject foreign/tampered cursors; display retained Q2 outliers without modifying raw points.

### Tests first

- [X] T046 [P] [US6] Write `tests/Pace.IntegrationTests/Tracking/TrackCursorCompatibilityTests.cs`: a LEGACY-formatted Activity token encoded with original purpose/payload survives provider extraction; shared ring restart/active+prior rotation (including expired prior private cert) and old/new token decryption work, actual new key used, cross-purpose tokens rejected. Preserve startup validation/platform load flags. Covers T33–T34.

- [X] T047 [P] [US6] Write `tests/Pace.IntegrationTests/Tracking/GetActivityTrackTests.cs`:1001 stable points default100/limits1/500/changed continuation size, correct next/hasMore, no duplicates/omissions, empty read/no write, owner/activity/version/shape/4096-byte cursor checks, snapshot consistency and Q2 late-Finish page/reference/frozen context with new invalid point rejection. Covers T30,T32–T35.

### Implementation

- [X] T048 [US6] Extract API-only singleton `src/Pace.Api/Security/CursorDataProtectionProvider.cs` from `src/Pace.Api/Activities/ProtectedActivityHistoryCursorCodec.cs` with existing `ActivityCursorKeyConfiguration.cs`/options. Preserve standalone key ring/default path/discriminator, original Pace.Activities.HistoryCursor.v1 payload/purpose, active/prior private-key ownership/disposal and macOS/Linux load flags. Register in Program.cs; do not replace global IDataProtectionProvider, duplicate key settings or change auth keys.

- [X] T049 [US6] Implement plain `src/Pace.Application/Tracking/ITrackCursorCodec.cs` and API `src/Pace.Api/Tracking/ProtectedTrackCursorCodec.cs`: purpose Pace.Tracking.PointCursor.v1, v1 IdentityId/AthleteId/activity/positive Int64 lastSequence payload,4096 UTF8 byte bound, no expiry/page-size binding. Raw oversize400; within-bound bad/tampered/version/foreign/empty cursor422; distinct purpose cannot decode old Activity tokens.

- [X] T050 [US6] Implement keyset page operation in `src/Pace.Infrastructure/Tracking/EfTrackReadRepository.cs` and `src/Pace.Application/Tracking/GetActivityTrack/GetActivityTrackQuery.cs`, validator and handler. Sequence ASC >last, default100/max500, fetch limit+1 (hard501), no route materialization/metrics. Derive for returned points only "PendingFinalInterval / WithinFinalInterval / OutsideFinalInterval" against declared/frozen bounds±5s; no mutable flags, route-wide classification count or changing-Receiving snapshot promise.

- [X] T051 [US6] Add `src/Pace.Api/Contracts/Tracking/TrackPointResponse.cs`, `TrackPageResponse.cs` and GET track-points in `src/Pace.Api/Endpoints/TrackingEndpoints.cs`: all8 original point fields plus timeClassification, envelope activityId/items/nextCursor/hasMore/classificationReference, optional values nullable. Strict query parsing, owner admission/no-store/tracking.read, shared errors, scoped handler/cursor DI; no owner Version/ETag/If-Match/304.

- [X] T052 [US6] Implement `src/Pace.Api/Tracking/TrackingOpenApi.cs` and additive metadata/security registration in `src/Pace.Api/Authentication/OpenApiSecurity.cs`/Program.cs. Document all4 operations/IDs, explicit DTOs/typed incomplete errors/replay header/limits/bearer requirement; verify generated API against `specs/005-gps-tracking/contracts/openapi.yaml` (JSON-compatible YAML,4paths/13schemas), no fake endpoints or drift.

- [X] T053 [US6] Run US6, the complete four-route US5 matrix and original Activity cursor regression; save1001-point/cross-host/legacy-token/Q2/read-only SQL evidence in `specs/005-gps-tracking/implementation-evidence.md`. Confirm immutable raw coordinates/provenance/acknowledgements and frozen completed reference.

**Checkpoint**: All four operations work; private ordered retrieval and Q2 are verified over real persistence and durable keys.

## Phase 9: Polish and cross-cutting acceptance

Certify the whole feature, migration compatibility, bounded queries and documentation with actual evidence. No deployment or destructive database action is implied.

- [X] T054 Complete `tests/Pace.IntegrationTests/Persistence/TrackingMigrationTests.cs` for fresh database and previous-five→AddGpsTracking upgrade with seeded prior Identity/Athlete/Activity/receipt data. Exercise all named checks/FKs/PK uniqueness/NaN/infinities/geographic axes and preserved PostGIS; compare historical migration hashes, dependency graph/pins and current model snapshot. Covers T39; no live database or automatic startup migration.

- [X] T055 Complete `tests/Pace.IntegrationTests/Tracking/TrackingQueryBoundTests.cs` and `tests/Pace.ArchitectureTests/TrackingBoundaryTests.cs`: SQL capture/representative EXPLAIN on long/sparse routes proves bounded exact/neighbor/touched-gap queries, status101/page501, no per-point network loop/whole-route scan/missing-number enumeration/GET writes/foreign private queries/Activity updates. Verify same-context snapshot/lock proofs, not only SQL text. Covers T35,T40.

- [X] T056 [P] Update `docs/tracking-synchronization.md`, `docs/architecture.md`, `docs/database-migrations.md`, `docs/environment-variables.md`, `README.md` and `.env.example` to match implemented four contracts, Q1/Q2/offline flow/errors/retry/backoff, rate/body/lock/range settings and reused durable cursor ring. Document explicit additive SQL application, binary rollback retaining sensitive receipts and separate destructive Down decision; no new secret values, provider or Flutter implementation.

- [X] T057 [P] Review `docs/adr/0006-tracking-ingestion-consistency.md`, `docs/adr/README.md` and `specs/005-gps-tracking/{plan.md,quickstart.md}` against final behavior/operations; preserve Proposed status unless maintainer explicitly accepts, and preserve other ADR statuses. Record differences honestly; do not silently change approved Q1/Q2/spec/source/checklist.

- [X] T058 Execute `specs/005-gps-tracking/quickstart.md` against disposable real PostGIS: delayed Finish→Processing, restart, out-of-order batches/repair/Q1/empty and nonempty completion/Q2/pages, newer active run unchanged, real dependency faults and actual diagnostic capture. Record actual results/artifacts and acceptance T01–T40→test names in `specs/005-gps-tracking/implementation-evidence.md`; no runtime certification from documentation alone.

- [X] T059 Run final restore, Release build and all Debug Unit/Integration/Architecture suites using `Pace.sln`/existing Microsoft.Testing.Platform conventions after focused tests pass. Review idempotent migration SQL/model drift and generated OpenAPI, preserve all SPEC001–004 tests, reconcile all40 FR and14 SC through T01–T40 in `specs/005-gps-tracking/implementation-evidence.md`, and mark only proven tasks complete in `specs/005-gps-tracking/tasks.md`. Record actual counts/warnings/errors and remaining blockers; no claimed deployment, fabricated metrics/worker or success with mandatory failures.

## Dependencies and execution order

```mermaid
flowchart LR
    Setup[Setup] --> Foundation[Foundation]
    Foundation --> US1[US1: atomic batches]
    US1 --> US2[US2: offline progress]
    US1 --> US3[US3: retry proof]
    US2 --> US4[US4: manifest completion]
    US3 --> US4
    US4 --> US5[US5: privacy verification]
    US5 --> US6[US6: point pages]
    US6 --> Final[Full acceptance]
```

The default execution is phase order. US2 and US3 can have disjoint tests authored after US1; serialize shared executor/repository corrections and run the US3 integrity checkpoint before US4. These are honest technical dependencies, not claims that every story starts from an empty database. Each independent test uses its own real fixtures and needs no manual execution of another story. US5 privacy is foundational on every earlier route; its dedicated phase broadens verification. US6 repeats the privacy matrix with its fourth route.

Within each story: write tests/red evidence → Domain/plain models → repository/executor and Application handler → API/DI → focused green integration checkpoint. The five mapping tasks are sequential by default because child/provenance FKs share schema decisions. The migration follows all mappings and precedes real write tests becoming green. Never modify migrations/snapshot concurrently.

## Parallel execution examples per story

Only explicitly `[P]` tasks run concurrently, after the phase prerequisites. Test authoring can be concurrent on disjoint files; running tests that share mutable fixtures is serialized.

- US1: author T010 and T011 concurrently; integrate before implementation changes.
- US2: T026 may be authored alongside disjoint US1/US3 test work after US1; its read-repository/DI implementation remains sequential.
- US3: author T031 and T032 concurrently; integrate before implementation changes.
- US4: author T035 and T036 concurrently; integrate before implementation changes.
- US5: author T041 and T042 concurrently; integrate before implementation changes.
- US6: author T046 and T047 concurrently; integrate before implementation changes.

Documentation tasks marked `[P]` can run together after source contracts stabilize: they edit separate files. Architecture-test authoring may run alongside the foundation integration tests; shared central-error and context changes are sequential. This is scheduling guidance, not an instruction to spawn agents.

## Implementation strategy

1. Deliver the safe MVP through Phase3: Setup + Foundation + US1. Demonstrate a durable private atomic spatial batch, Q1, immutable receipt replay and rejected-write rollback. This is an ingestion increment, not a claim that all SPEC005 is complete.
2. Add bounded synchronization/repair (US2), prove full retry/race recovery (US3), then manifest completion/frozen Q2 context (US4).
3. Complete diagnostic/privacy/abuse checks (US5), add point pages/shared durable cursors and finish Q2 HTTP assertions (US6), and rerun the four-route privacy matrix.
4. Complete additive migration/SQL/architecture/quickstart/full-regression evidence and documentation. Update task boxes only with actual evidence. No stage authorizes deployment or destructive Down.

## Acceptance traceability

Every scenario below inherits its exact FR/SC mapping from `testing-strategy.md`. Together these40 scenarios cover FR-001–FR-040 and SC-001–SC-014. Dedicated test-writing tasks identify primary scenarios; final acceptance reconciles named tests rather than treating this table as proof of runtime success.

| Acceptance scenario | Implementation/test tasks |
| --- | --- |
| T01 | T011, T041, T058, T059 |
| T02 | T011, T041, T042, T058, T059 |
| T03 | T011, T041, T058, T059 |
| T04 | T010, T011, T041, T058, T059 |
| T05 | T010, T011, T058, T059 |
| T06 | T010, T011, T058, T059 |
| T07 | T010, T011, T032, T058, T059 |
| T08 | T026, T058, T059 |
| T09 | T010, T011, T058, T059 |
| T10 | T011, T032, T058, T059 |
| T11 | T011, T032, T058, T059 |
| T12 | T010, T011, T032, T058, T059 |
| T13 | T026, T058, T059 |
| T14 | T010, T058, T059 |
| T15 | T010, T058, T059 |
| T16 | T011, T058, T059 |
| T17 | T004, T011, T031, T058, T059 |
| T18 | T011, T031, T058, T059 |
| T19 | T011, T031, T058, T059 |
| T20 | T011, T032, T058, T059 |
| T21 | T026, T058, T059 |
| T22 | T026, T058, T059 |
| T23 | T035, T036, T058, T059 |
| T24 | T035, T036, T058, T059 |
| T25 | T035, T036, T058, T059 |
| T26 | T036, T058, T059 |
| T27 | T036, T058, T059 |
| T28 | T036, T058, T059 |
| T29 | T036, T058, T059 |
| T30 | T035, T036, T047, T058, T059 |
| T31 | T032, T058, T059 |
| T32 | T047, T058, T059 |
| T33 | T046, T047, T058, T059 |
| T34 | T046, T047, T058, T059 |
| T35 | T026, T047, T055, T058, T059 |
| T36 | T004, T041, T042, T058, T059 |
| T37 | T041, T058, T059 |
| T38 | T042, T058, T059 |
| T39 | T011, T054, T058, T059 |
| T40 | T003, T055, T058, T059 |

## Task inventory

| Phase/story | Tasks |
| --- | --- |
| Phase 1: Setup | 2 (T001–T002) |
| Phase 2: Foundational — blocks every story | 7 (T003–T009) |
| Phase 3: US1 — Upload my recorded GPS observations (P1; MVP) | 16 (T010–T025) |
| Phase 4: US2 — Resume synchronization after connectivity returns (P1) | 5 (T026–T030) |
| Phase 5: US3 — Retry safely without duplicate or conflicting GPS data (P1) | 4 (T031–T034) |
| Phase 6: US4 — Verify and finalize the entire route upload (P1) | 6 (T035–T040) |
| Phase 7: US5 — Keep my exact location private (P1) | 5 (T041–T045) |
| Phase 8: US6 — Retrieve my route in acquisition order (P2) | 8 (T046–T053) |
| Phase 9: Polish and cross-cutting acceptance | 6 (T054–T059) |

Total: **59 tasks**; **14** marked `[P]`. All59 tasks are now verified complete; original sequential IDs, story labels and file-path conventions are retained. See implementation-evidence.md for actual results.
