# Tasks: SPEC-004 — Running Activities Management policy revision

**Input**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md), [data-model.md](data-model.md), [behavior contract](contracts/behavior.md), [OpenAPI](contracts/openapi.yaml), [sequences](sequences.md), [testing strategy](testing-strategy.md), [quickstart](quickstart.md).
**Generated**: 2026-12-03.
**Status**: All32 revision tasks completed2026-12-03; actual implementation and verification evidence is in quickstart.md. Task generation itself performed no production implementation.
**Scope**: Remaining revision work only. The previous79 completed tasks and295-test evidence are retained under [history/2026-11-30](history/2026-11-30/tasks.md); current IDs restart at T001 within this revision and do not revoke historical completion.
**Tests**: Mandatory in SPEC-004. Write tests before the related change and record meaningful behavioral red where the old policy fails. Shared fixes may make later new tests pass immediately; record that honestly rather than inventing a failure or mutating correct behavior to manufacture one.
**Format**: `- [ ] Tnnn [P?] [USn?] Description with exact repository-relative paths`.

## Execution and path conventions

- Preserve the four projects, pins, existing authentication/profile/module boundaries, global Problem Details writer and historical migrations. No project initialization, replacement architecture, worker/GPS feature, new dependency or Git repository is needed.
- [P] means separate-file work may be authored concurrently **after all listed dependencies pass**. It does not authorize sub-agents or concurrent builds, migration generation, fixture/database mutation or edits to the same file. Serial tasks touching shared coordinator/repository/mapping/snapshot/tests remain serial.
- Phase checkpoints must pass before dependent phases. Dependencies listed on tasks are additional constraints; tests precede production changes. Work against disposable test owners/databases only. Downgrade tests create their own database and never mutate the shared test-host schema concurrently.
- Public requests/responses, exact12 fields, seven operations, lowercase codes, timing/precision, snapshot version1/cursor version1, PK/FK/check/journal/pause semantics and600/120 rate defaults remain unchanged except the active-state policy. Refer to data-model.md for retained constraints; no entity-field addition/type/nullability change is planned.
- Active is InProgress/Paused only. Keep the physical ux_running_activities_nonterminal_athlete legacy name but narrow its filter. Multiple Processing records may coexist with one active. Processing itself still rejects new mutations; receipt lookup precedes new-state/availability checks.

## Phase 1: Setup — Preserve the implemented baseline

**Goal**: Establish fresh evidence and revision boundaries without recreating infrastructure.

**Independent Test / Checkpoint**: Recorded baseline and unchanged project/package/migration history.

- [X] T001 Run `dotnet restore Pace.sln`, `dotnet build Pace.sln --configuration Release --no-restore` and `dotnet test --solution Pace.sln --configuration Debug`; record fresh commands, actual counts/failures/warnings in specs/004-running-activities/quickstart.md. The archived295-pass result is historical, not a fresh run. Dependencies: None. Coverage: A36.
- [X] T002 Review Directory.Packages.props, src/Pace.Domain/Pace.Domain.csproj, src/Pace.Application/Pace.Application.csproj, src/Pace.Infrastructure/Pace.Infrastructure.csproj, src/Pace.Api/Pace.Api.csproj and src/Pace.Infrastructure/Persistence/Migrations/; record existing references/four migration IDs and revision scope in specs/004-running-activities/quickstart.md. Preserve existing79 tasks in specs/004-running-activities/history/2026-11-30/tasks.md; no new Git repository, package/project or historical migration edit. Dependencies: T001. Coverage: A36.

## Phase 2: Foundational — Reusable real-infrastructure fixtures

**Goal**: Reuse real owner/JWT/PostgreSQL/cursor/race/fault infrastructure for every story.

**Independent Test / Checkpoint**: Helpers create genuine accepted lifecycle facts and do not bypass the active index.

- [X] T003 Add tests/Pace.IntegrationTests/Infrastructure/ActivityProcessingTestData.cs using existing ActivityTestData.cs, PaceApiFactory.cs and actual start/finish routes to prepare an owned Processing run and capture its start/finish operation IDs, snapshots and persisted versions. Support repeated calls after the new policy exists; no fake auth, direct status rewriting or successful persistence stub. Reuse existing ActivityRaceGate.cs/ActivityFaultInterceptor.cs as-is unless a later demonstrated case requires a focused extension. Dependencies: T002. Coverage: R01–R12.

## Phase 3: User Story 1 — Start my private run (P1)

**Goal**: A new run is allowed with Processing history; one active run remains globally enforced.

**Independent Test / Checkpoint**: With retained Processing records: a distinct start201; a second InProgress/Paused start409; exact retries replay. Database metadata/upgrade/reversal prove the invariant.

- [X] T004 [P] [US1] Extend tests/Pace.UnitTests/Activities/ActivityOperationCoordinatorTests.cs with availability cases for Processing versus InProgress/Paused and old accepted start replay while another run occupies the active slot. Initially use the real current port name so tests compile before rename; assert no save/key reservation on rejected starts and unchanged eligibility/replay/UUID-before-slot ordering. Observe relevant red against the old policy. Dependencies: T003. Coverage: R04,R07; A03,A13,A17.
- [X] T005 [P] [US1] Add tests/Pace.IntegrationTests/Activities/ActivityProcessingPolicyTests.cs for new Start201 with one and several Processing roots, InProgress/Paused exclusion409, another account still isolated and old roots/receipts unchanged in fresh contexts. Use the genuine helper; at least3 pending runs may coexist with one active. Do not add a cross-run timestamp or pending-count limit. Record meaningful red against the old query/index. Dependencies: T003. Coverage: R01,R03,R04; A10.
- [X] T006 [P] [US1] Extend tests/Pace.IntegrationTests/Activities/ActivityPersistenceTests.cs to require the exact revised filter "status IN ('InProgress','Paused')" on legacy ux_running_activities_nonterminal_athlete, and direct real-PostgreSQL acceptance of multiple Processing plus one active/rejection of a second InProgress or Paused. Preserve root "Exactly the five canonical names", "Present exactly for Processing/Completed; >=start", "Nonempty random application-managed token, IsConcurrencyToken/ValueGeneratedNever" and all existing named PK/FK/check/pause/journal/history indexes. No field/type/nullability change is planned. Observe red against old metadata/constraint. Dependencies: T003. Coverage: R04,R11; A32.
- [X] T007 [P] [US1] Add tests/Pace.IntegrationTests/Activities/ActivityPolicyMigrationTests.cs using a separately created disposable database: target20261201045341_AddRunningActivities, seed actual accepted old-policy lifecycle facts, capture roots/pauses/receipts, then require the new migration and compare all IDs/owners/timestamps/versions/semantic/snapshot data plus PostGIS. Add full fresh-chain checks, compatible Down/reapply and incompatible Down refusal for multiple Processing or Processing+active; failed reversal must retain current index and migration-history row with no changed/deleted data. Before new migration generation, require its presence in the migration inventory: this assertion must fail while it is absent and pass after generation; do not rely on a compile failure. Dependencies: T003. Coverage: R11,R12; A32.
- [X] T008 [US1] Rename HasNonTerminalAsync to HasActiveAsync together in src/Pace.Application/Activities/IActivityRepository.cs, ActivityOperationCoordinator.cs, src/Pace.Infrastructure/Activities/EfActivityRepository.cs, tests/Pace.UnitTests/Activities/ActivityOperationCoordinatorTests.cs and both decorators in tests/Pace.IntegrationTests/Activities/ActivityRaceTests.cs. Narrow the repository query/fake to InProgress/Paused only; preserve cancellation, typed Result<bool>, scoped receipt precedence, UUID checks, exact known-constraint recovery and no automatic reapply. No compatibility alias retaining the misleading name. Dependencies: T004, T005, T006, T007. Coverage: FR005,FR013–FR016.
- [X] T009 [US1] Update src/Pace.Infrastructure/Persistence/Configurations/RunningActivityConfiguration.cs to keep the physical ux_running_activities_nonterminal_athlete name and use exact "status IN ('InProgress','Paused')". Generate AllowMultipleProcessingActivities in src/Pace.Infrastructure/Persistence/Migrations/ with Infrastructure as project/startup-project, its tool-generated timestamp/designer and PaceDbContextModelSnapshot.cs. Up/Down use ordinary transactional same-name index replacement only; incompatible Down must fail transactionally without altering facts. Preserve four historical migrations, no data/column/table rewrite, no CONCURRENTLY or startup migration. Dependencies: T008. Coverage: R11,R12; FR005,FR029.
- [X] T010 [US1] Run the affected unit/route/constraint/upgrade/reversal tests from T004–T009; inspect idempotent migration SQL and has-pending-model-changes with Infrastructure project/startup-project, recording actual ID/results in specs/004-running-activities/quickstart.md. Verify only the index predicate changes and all accepted old data survives. Apply only to disposable test databases; record any baseline tests whose old blocking assertions await the explicitly scheduled US3 update. Dependencies: T009. Coverage: R01,R03,R04,R07,R11,R12.

## Phase 4: User Story 2 — Pause and resume without corrupting timing (P1)

**Goal**: A current run can pause/resume while earlier runs remain Processing.

**Independent Test / Checkpoint**: Pause/resume only change the active run; its interval/totals/sequence are correct and every retained Processing record stays frozen.

- [X] T011 [US2] Extend tests/Pace.IntegrationTests/Activities/ActivityLifecycleEndpointTests.cs with retained Processing history plus a newer active run that pauses/resumes; compare prior roots/receipts before/after. Check one open interval, exact old pause replay and invalid new pause/resume conflicts; source timing remains per-run, including equal/offset/subsecond instants. Shared US1 changes should suffice; do not fabricate a red failure when unchanged Domain behavior already passes. Dependencies: T010. Coverage: A05,A18,A20; R03,R07.
- [X] T012 [US2] Verify src/Pace.Domain/Activities/RunningActivity.cs needs no transition change by running tests/Pace.UnitTests/Activities/ActivityLifecycleTests.cs and the new T011 scenario; retain interval rules "Accepted Pause sequence, >1", "Resume/Finish/Discard iff closed", "At most one pause interval MAY be open" and existing elapsed=paused+moving arithmetic. Record outcomes in specs/004-running-activities/quickstart.md; correct production code only for an actual demonstrated invariant defect within revised scope. Dependencies: T011. Coverage: FR006,FR009–FR011; SC002–SC003,SC008.

## Phase 5: User Story 3 — Finish and preserve a run for later processing (P1)

**Goal**: Finish from running/paused freezes the old run and releases the recording slot.

**Independent Test / Checkpoint**: Both finish branches202 allow a subsequent Start201; old Processing still rejects every new lifecycle mutation and exact Finish replay remains202.

- [X] T013 [US3] Update tests/Pace.IntegrationTests/Activities/ActivityLifecycleEndpointTests.cs: replace only the superseded post-finish blocked-start assertion with201, and make both branches of Finish_or_discard_while_paused attempt the next start. Preserve2700/300/2400 example, closed pause identity, original frozen finish snapshot/receipt and independent new-run sequence1. Do not change Finish to Completed or claim a scheduled job. Dependencies: T012. Coverage: R01,R02; A06,A07,A10.
- [X] T014 [P] [US3] Extend tests/Pace.IntegrationTests/Activities/ActivityFinalAcceptanceTests.cs with retained Processing alongside a new active run while keeping the existing Processing/Completed/Discarded new-mutation rejection matrix. Replace magic migration count4 with expected ordered IDs including the actual generated policy migration. Verify original finish time/Version/receipt stay unchanged across new runs and a fresh host. Dependencies: T013. Coverage: R01,R02,R03; A09,A22,A32.
- [X] T015 [P] [US3] Strengthen tests/Pace.IntegrationTests/Activities/ActivityOpenApiContractTests.cs against specs/004-running-activities/contracts/openapi.yaml and contracts/behavior.md: seven operations, unchanged statuses/security/headers/exact12 fields plus start/finish policy descriptions that say only InProgress/Paused block and Finish does not schedule processing. Add meaningful metadata assertions before descriptive metadata changes; avoid brittle whole-document string equality. Dependencies: T013. Coverage: A35; FR028–FR029.
- [X] T016 [US3] Update only applicable descriptive metadata in src/Pace.Api/Activities/ActivityOpenApi.cs and src/Pace.Api/Endpoints/ActivityEndpoints.cs to pass T015: Processing remains pending/frozen and does not occupy the active slot. Preserve201/replay200, Finish202 first/replay, Location, Idempotency-Replayed, no-store, exact DTO schemas and existing Bearer/ProblemDetails response ownership; no endpoint/field/code/ETag/If-Match/304 addition. Dependencies: T014, T015. Coverage: A35; FR018,FR024–FR029.

## Phase 6: User Story 4 — Discard a run safely (P1)

**Goal**: Discarding the current run still frees its slot without deleting pending history.

**Independent Test / Checkpoint**: With earlier Processing runs, discard a running/paused current run, replay it unchanged and start a replacement; retain all previous roots/receipts.

- [X] T017 [US4] Extend the discard coverage in tests/Pace.IntegrationTests/Activities/ActivityLifecycleEndpointTests.cs and retained Domain tests/Pace.UnitTests/Activities/ActivityLifecycleTests.cs for Processing history plus a newer InProgress/Paused run. Assert discard closes its own pause, freezes at discard, FinishedAt remains null, no physical deletion, exact replay200, new terminal mutations409 and next Start201. Old Processing never becomes discarded or completed. Existing Domain implementation should be preserved where tests already pass. Dependencies: T016. Coverage: A08,A09,A10,A14; FR019; SC012.

## Phase 7: User Story 5 — Reconcile offline and competing-device operations (P1)

**Goal**: Revised availability must not weaken durable replay, race safety or uncertain-commit recovery.

**Independent Test / Checkpoint**: Two hosts converge on one active winner; before/after actual Finish commit faults reconcile correctly while old and new run facts remain isolated.

- [X] T018 [P] [US5] Extend tests/Pace.UnitTests/Activities/ActivityOperationCoordinatorTests.cs to replay an accepted old Start/Finish while a newer run is active; changed activity/action/sequence/occurrence under the scoped key still409 and current eligibility is checked first. Retain existing basic precision/future/sequence/cancellation no-save cases; no cross-run chronology constraint or key expiry. Dependencies: T017. Coverage: R07; A13–A15,A17–A20.
- [X] T019 [P] [US5] Extend tests/Pace.IntegrationTests/Activities/ActivityProcessingPolicyTests.cs with fresh-host exact old Start/Finish replay200/202 during a newer active run, same-account changed-key conflict, other-identity independent key scope and foreign identifier404 before receipt disclosure. Compare both roots/versions and journal/pause counts in fresh contexts; captured errors/logs must not expose foreign payloads or raw exception details. Dependencies: T017. Coverage: R03,R07; A14,A17,A23,A34.
- [X] T020 [P] [US5] Extend tests/Pace.IntegrationTests/Activities/ActivityRaceTests.cs with20 distinct starts and20 identical starts across two independent hosts when Processing history exists. Gate after preflight using ActivityRaceGate.cs; require one newly active winner,19 distinct-key conflicts or equivalent identical replays, one accepted new receipt, and no changed prior Processing data. Count active/candidate roots separately from total history; preserve existing next-sequence/pause race tests. Dependencies: T017. Coverage: R05,R06; A11,A12,A16.
- [X] T021 [US5] Add deterministic Finish/Start interleavings in tests/Pace.IntegrationTests/Activities/ActivityRaceTests.cs using existing test-only repository decorators/barriers: a pre-Finish active observation may409; after actual commit a fresh start may201; rejected unchanged activity/operation IDs remain retryable. Also compete distinct start candidates around slot release and prove never two active rows/no orphans. Do not use sleeps or require every overlapping start to succeed. Dependencies: T020. Coverage: R08; FR005,FR016; SC004,SC007.
- [X] T022 [P] [US5] Extend tests/Pace.IntegrationTests/Activities/ActivityCommitUncertaintyTests.cs using existing Infrastructure/ActivityFaultInterceptor.cs armed only immediately before Finish. Before-commit fault503 leaves root/pause/sequence/Version/receipt unchanged and blocks a new start; after successful Finish the same rejected new-start IDs may201. After-actual-commit fault503 preserves exactly one Finish receipt, allows different Start201, then fresh-host exact old Finish replay202 with newer root unchanged. Preserve existing Start fault tests; no fake commit/hidden retry. Dependencies: T017. Coverage: R09,R10; A30,A31.
- [X] T023 [US5] Run T018–T022 and audit src/Pace.Infrastructure/Activities/EfActivityRepository.cs, ActivityOutcomeSerializer.cs and src/Pace.Application/Activities/ActivityOperationCoordinator.cs against actual results. Preserve disposed-context receipt-first recovery, full tuple equality, legacy named index allowlist, original-Version atomic root/pause/receipt saves, known wrapper503 and unknown constraint500. Make only corrections evidenced by a failure; do not add a broad catch, process lock, automatic reapply, compensating delete or new snapshot version. Record outcomes in specs/004-running-activities/quickstart.md. Dependencies: T018, T019, T020, T021, T022. Coverage: R05–R10; A13–A17,A30–A31.

## Phase 8: User Story 6 — View my activity details and history (P2)

**Goal**: Retained Processing history and the one active run remain private, stable and bounded.

**Independent Test / Checkpoint**: Details/history after a fresh host show unchanged pending totals plus live active observations; filters and protected cursors traverse the complete matching owned set exactly once.

- [X] T024 [P] [US6] Extend tests/Pace.IntegrationTests/Activities/ActivityReadTests.cs with at least3 Processing plus one active run: detail/history statuses and frozen old totals, Processing/InProgress/Paused filters and inclusive-from/exclusive-to bounds; absent/foreign IDs remain404 and reads preserve root Version/reception/receipt count. Keep existing empty response, exact12 fields, no-store and no ETag/304 contract. Dependencies: T023. Coverage: R03,R07; A21–A23,A25.
- [X] T025 [P] [US6] Extend tests/Pace.IntegrationTests/Activities/ActivityHistoryCursorTests.cs with mixed retained states including Processing and one active across at least105 owned records and two hosts; preserve existing tied-start105-Discarded coverage. Traverse pages without omissions/duplicates in PostgreSQL UUID order; use limits1/20/100 and changed continuation limit, exact filters, owner isolation and existing durable-key/restart/rotation regressions. Do not rotate cursor purpose/version or alter persisted key configuration for this policy. Dependencies: T023. Coverage: R03; A24–A26.
- [X] T026 [US6] Extend query-shape verification in tests/Pace.IntegrationTests/Activities/ActivityPersistenceTests.cs using Infrastructure/ActivitySqlCapture.cs: HasActiveAsync excludes Processing and is owner-scoped; history remains root-only, bounded limit+1/no N+1/no writes or journal/closed-pause loads. Inspect EXPLAIN with representative active/Processing mixes and both history indexes; record actual plans in specs/004-running-activities/quickstart.md. Small-table sequential scans alone are not an SLA failure; change indexes only for a demonstrated planned need. Dependencies: T024, T025. Coverage: R03,R11; A33; FR022–FR023,FR030.

## Phase 9: Polish and cross-cutting verification

**Goal**: Align operating guidance and prove the entire revision without claiming deployment or maintainer approval.

**Independent Test / Checkpoint**: Revised A01–A36/R01–R12 map to executed tests, final required checks pass and all completed markers have actual evidence.

- [X] T027 [P] Update README.md, docs/architecture.md and docs/activity-synchronization.md to say only InProgress/Paused block starts, multiple Processing coexist with one active, old Finish replay stays historical and no processor/job is fabricated. Keep stable UUID/sequence queue, original occurrence,429 backoff/uncertain-commit reconciliation and unchanged Flutter Authorization Code with S256 PKCE; implement no Flutter code. Dependencies: T026. Coverage: FR005,FR013–FR018,FR028.
- [X] T028 [P] Update docs/database-migrations.md with actual new migration ID, retained legacy physical index name, exact narrowed predicate and controlled all-host write-drained rollout: reviewed schema before revised binary fleet, no mixed-version/zero-downtime/startup-migration promise. Explain conditional non-destructive Down and roll-forward preference when multiple Processing or Processing+active violates the old broader rule; no data deletion or forced completion. Dependencies: T026. Coverage: R11,R12; FR029.
- [X] T029 Review docs/adr/0005-activity-lifecycle-replay.md and docs/adr/README.md against implemented code/evidence. Record real review date, revised active-index decision and observed verification; keep Proposed until actual maintainer acceptance and preserve previous ADR statuses. Keep old policy/295-test evidence under specs/004-running-activities/history/2026-11-30; no fabricated approval or deployment. Dependencies: T027, T028. Coverage: FR029–FR030.
- [X] T030 Execute the focused scenario/migration/query checks in specs/004-running-activities/quickstart.md on disposable infrastructure, reserving its final full-solution restore/build/test commands for T031, and complete specs/004-running-activities/testing-strategy.md traceability: R01–R12 plus revised A01–A36/FR001–FR030/SC001–SC013 to actual executed methods/results, upgrade/Down/SQL/model and query-plan evidence. Map existing signed-JWT/strict-binding/rate/ProblemDetails/header/single-writer/exported-trace/privacy/architecture regressions, including prior SPEC001–003, to the final T031 run; do not replace them with fake auth or passing placeholders. Dependencies: T029. Coverage: A01–A36; R01–R12.
- [X] T031 Run final `dotnet restore Pace.sln`, `dotnet build Pace.sln --configuration Release --no-restore` and `dotnet test --solution Pace.sln --configuration Debug`, then final idempotent SQL/model-drift review using Infrastructure project/startup-project. Record exact actual counts/duration/failures/skips and Release warnings/errors in specs/004-running-activities/quickstart.md; resolve mandatory failures before completion. No shared/production database update, live OIDC/key-store change, image push or deployment. Dependencies: T030. Coverage: A36; SC013.
- [X] T032 Reconcile specs/004-running-activities/plan.md, revision-2026-12-03.md, quickstart.md and tasks.md with actual implementation state/evidence; mark only demonstrated completed tasks and replace old/stale handoff language. Preserve spec/checklist/history requirements and source documents. Record remaining release provisioning/review separately from completed code; no invented runtime certification or maintainer acceptance. Dependencies: T031. Coverage: FR029–FR030.

## Dependencies & Execution Order

### Phase dependencies

1. Setup T001–T002 establishes a fresh baseline and immutable historical scope.
2. Foundation T003 prepares a reusable actual-route Processing fixture; no new production infrastructure.
3. US1 T004–T010 writes revision tests, changes the concrete active query, generates/reviews the additive migration and proves the actual database invariant. This blocks every dependent revised flow.
4. US2 T011–T012 verifies that the existing pause/resume lifecycle remains isolated from earlier pending runs.
5. US3 T013–T016 completes finish→new-start coverage, retains terminal rejection and aligns descriptive HTTP metadata. Shared endpoint/test files require serial integration.
6. US4 T017 verifies discard remains a safe release with retained Processing history. No new Domain method is presumed necessary.
7. US5 T018–T023 completes cross-run replay/ownership,20-request races, finish/start observation order and actual Finish commit-uncertainty proof.
8. US6 T024–T026 completes mixed-state private reads/history/cursors and bounded query evidence.
9. Polish T027–T032 aligns operational/mobile docs, real proposed ADR state and all final executed evidence.

```mermaid
graph TD
    Setup[T001-T002 Setup] --> Foundation[T003 Real fixtures]
    Foundation --> US1[T004-T010 US1 active query and schema]
    US1 --> US2[T011-T012 US2 pause/resume regression]
    US2 --> US3[T013-T016 US3 finish and metadata]
    US3 --> US4[T017 US4 discard regression]
    US4 --> US5[T018-T023 US5 replay and races]
    US5 --> US6[T024-T026 US6 reads/history]
    US6 --> Docs[T027-T029 docs and ADR]
    Docs --> Validation[T030-T032 final evidence]
```

These are implementation dependencies caused by shared files/contracts, not a requirement to run every user journey to test one story. Each story's Independent Test can provision its own valid owned fixtures. Domain behavior and seven existing routes are already implemented; only the policy and affected acceptance evidence change.

### Within a story

New tests → meaningful old-policy red when applicable → concrete narrow implementation → real PostgreSQL/route checkpoint. API metadata assertions precede descriptive metadata. Migration generation waits for a compiling renamed port and reviewed failing model/upgrade requirements. Later tests may immediately pass through earlier shared changes; retain that evidence rather than introducing a fake failure. Never edit historical migrations to make the new tests pass.

### Parallel execution examples by story

| Story | Safe authoring opportunity after prerequisites | Serialized work |
| --- | --- | --- |
| US1 | T004 units, T005 route policy, T006 existing persistence cases and T007 isolated migration cases use separate files after T003. | T008 port/callers/fakes/decorators; T009 mapping/new migration/snapshot; T010 execution/review. Do not run parallel migrations/builds against one working tree/database. |
| US2 | No useful intra-story parallel task; one shared lifecycle endpoint file then its invariant checkpoint. | T011 then T012. |
| US3 | T014 retained terminal/migration-ID coverage and T015 OpenAPI assertions use separate files after T013. | T013 shares lifecycle tests with US2/US4; T016 metadata follows both tests. |
| US4 | No useful intra-story parallel task; T017 is one focused regression slice. | Keep T017 after US3 because it shares the lifecycle file. |
| US5 | T018 units, T019 real policy/privacy, T020 race cases and T022 commit-fault cases can be authored in separate files after T017. | T021 edits ActivityRaceTests after T020; T023 production audit/result execution follows all cases. |
| US6 | T024 detail/history regression and T025 cursor/traversal cases use separate files after T023. | T026 persistence/query capture follows both and reuses the earlier persistence test file. |
| Polish | T027 mobile/architecture docs and T028 migration operating docs use separate files after T026. | ADR review T029, full validation T030–T031 and final state T032 depend on completed evidence. |

Parallel markers do not permit changing PaceApiFactory, the snapshot or common helpers from two tasks at once. Existing fixture registration/JWT behavior stays intact. No sub-agent delegation is required by this task breakdown.

## Acceptance traceability

| Revised scenario | Tasks |
| --- | --- |
| R01 — finish then new start | T005, T010, T013, T014 |
| R02 — paused finish then new start | T011–T014 |
| R03 — multiple Processing plus active, restart/private history | T005, T014, T017, T019, T024–T026 |
| R04 — active exclusion with pending history/direct DB | T004–T006, T008–T010 |
| R05 —20 distinct starts with pending history | T020, T023 |
| R06 —20 identical starts with pending history | T020, T023 |
| R07 — old replay during new active/ownership | T004–T005, T011, T014, T018–T019, T023–T024 |
| R08 — finish/start observation order | T021, T023 |
| R09 — before actual Finish commit | T022–T023 |
| R10 — after actual Finish commit | T022–T023 |
| R11 — old Activity→policy upgrade/model/SQL | T006–T010, T014, T026, T028, T030–T031 |
| R12 — compatible reversal / incompatible non-destructive refusal | T007, T009–T010, T028, T030–T031 |

Preserved A01–A36 remain mapped in testing-strategy.md and are verified by T001 and final T030–T031, alongside the focused new work. In particular: A03/A13–A17→T004/T018–T023; A05–A10/A18–A20→T011–T017 plus retained Domain/binding suites; A21–A26/A33→T024–T026; A27–A31/A34→existing strict transport/auth/error/rate/privacy/fault suites plus T019/T022/T030; A32→T006–T010/T014; A35→T015–T016; A36→T001–T002/T030–T032.

FR001–FR004/FR021/FR024–FR027: existing eligibility/privacy/shared-contract regressions plus T005/T019/T024/T030. FR005/FR007: T004–T010/T013–T014/T020–T023. FR006/FR008–FR011/FR018–FR019: T011–T017/T022. FR012–FR017: T004/T008/T018–T023. FR020/FR022–FR023: T024–T026. FR028: T015–T016/T027. FR029–FR030: T001–T002/T007/T009–T010/T028–T032. SC001–SC013 use testing-strategy.md's A/R mappings, with actual test methods/outcomes recorded in quickstart.md during implementation. No line-coverage percentage, capacity SLA or newly executed295-pass result is claimed here.

## Implementation Strategy

### MVP first

The smallest demonstrable revision is Setup/Foundation + US1: a genuine retained Processing run no longer blocks a new start, while the database still rejects a second active run. Demonstrate through existing routes and fresh-context database checks; do not pretend the older79 checkboxes or295-pass result validate it.

A coherent finish-to-next-run increment includes US2/US3 and the retained discard regression US4. Complete US5's reliability tests and US6's reconciliation/history checks plus final quality gates before reporting the whole revision complete. This task generation does not authorize an intermediate deployment or production migration.

### Incremental delivery

1. Preserve current implementation/evidence and establish the fresh baseline.
2. Test and replace the availability predicate in Application and PostgreSQL together.
3. Verify running/paused finish and discard with retained Processing history; align unchanged HTTP contracts' descriptions.
4. Prove all old accepted outcomes remain historical under a newer active run, including cross-host races and uncertain actual Finish commits.
5. Verify private mixed-state history and persistent protected cursors without changing their formats.
6. Update actual operating/mobile guidance, keep ADR Proposed, and record fresh full-suite/SQL/model evidence.

A migration downgrade is an isolated test or separately controlled operation; it must never erase valid new histories to force the old policy. Production release still requires reviewed SQL/write drain, all revised hosts, persistent keys and existing retention/TLS/backup requirements. No worker, Processing discard escape, fake Completed transition or cross-run chronology limitation is introduced.

## Task count and format review

32 completed tasks: Setup2, Foundation1, US1=7, US2=2, US3=4, US4=1, US5=6, US6=3, Polish6. Story work totals23; shared work totals9. 14 tasks are marked [P] with explicit prior dependencies and separate files. Every task has one completed checkbox, a unique sequential ID, appropriate story labels and concrete repository-relative paths. The original79 completed tasks remain archived; no runtime implementation result is asserted by generating this file.


### Generation validation — 2026-12-03

Document checks passed:32 unchecked sequential IDs,23 correctly labeled story tasks and9 shared tasks,14 separate-file parallel opportunities,concrete paths,earlier-only dependency references,local links and balanced diagram fences. The historical79 completed tasks remain archived. SHA-256 comparison confirmed all224 source/test files outside build outputs were unchanged. No extension-hook file exists; before/after-tasks hooks are inapplicable. These are task-document checks, not runtime tests or implemented revision evidence. Next command: `$speckit-analyze`.


### Implementation closure — 2026-12-03

All32 tasks completed. Fresh baseline295/295, final316/316,0skips; Release0warnings/0errors; model no drift. New migration20261203205842_AllowMultipleProcessingActivities was reviewed and tested only on disposable databases. Detailed R01–R12/A01–A36/FR/SC evidence, environment failure/recovery and meaningful red/green checkpoints are recorded in quickstart.md. Historical migrations/pins/project files and the quality checklist remain unchanged. ADR0005 remains Proposed; no deployment, shared migration or fabricated acceptance.
