# SPEC-004 revised-policy validation guide

**Revision**: 2026-12-03. Implementation and required verification completed; executed evidence is recorded below. The earlier planning guide by itself did not certify runtime behavior. Prior295/295 evidence is retained in [history](history/2026-11-30/quickstart.md); it applies to the former Processing-blocking policy. Use [testing strategy](testing-strategy.md), [contracts](contracts/behavior.md) and [data model](data-model.md) for expected outcomes.

## Prerequisites and fresh baseline

Use existing .NET10 toolchain/Microsoft.Testing.Platform, Docker and disposable PostgreSQL18/PostGIS Testcontainers. Preserve existing package pins. Tests use real signed-JWT/discovery fixtures; do not use live provider credentials, shared databases or production cursor keys. From repository root run and record actual results before implementation:

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

Add revised behavior tests and observe meaningful failures against the old policy before changing code. Do not treat the previous295 count as a new result. After implementation repeat all commands, record actual count/duration/warnings/failures/skips and resolve required failures.

## Migration and model review

Only during implementation, generate the new logical migration AllowMultipleProcessingActivities after20261201045341_AddRunningActivities. Infrastructure remains both project and startup-project; set ConnectionStrings__Pace to a disposable local database, never production. No API/OIDC startup is needed for EF tooling.

```sh
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output /tmp/pace-004-policy-review.sql
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

Inspect the generated SQL: the only revision schema delta replaces legacy ux_running_activities_nonterminal_athlete with UNIQUE(athlete_id) WHERE status IN ('InProgress','Paused'). Preserve all four historical migrations/tables/checks/other indexes and PostGIS. No state/data/receipt rewrite. Confirm the current EF model matches exactly and no pending changes remain.

Disposable upgrade checks must migrate through the existing Activity migration first, seed accepted owned activities/receipts using actual model/repository semantics, snapshot them, then apply the revision. Re-read original roots/pauses/receipts and compare IDs/owners/times/versions/semantic/outcome data. Verify multiple Processing plus one active succeed and a second active fails. Also verify a fresh database through the complete migration chain.

Test Down only on isolated disposable databases: compatible data may reverse/reapply. Multiple Processing, or Processing plus active for one athlete, must refuse the old broader uniqueness non-destructively. Confirm transaction rollback leaves revised index and migration-history row intact. Never delete, complete or discard user facts merely to force reversal. Do not run downgrade/cleanup commands against shared infrastructure.

## Revised end-to-end flow

1. Reuse current native OIDC Authorization Code with S256 PKCE sign-in; explicitly register Identity and Athlete using existing contracts. No new scope, auth system or provider change.
2. Start a private run with client activity/operation UUIDs, sequence1 and valid past occurrence:201/InProgress, Location, replay=false, no-store. Repeat exactly:200/replay=true/original snapshot.
3. Pause2 at12:15, resume3 at12:20 after start12:00, finish4 at12:45 (all valid past instants):202 Processing,2700 elapsed/300 paused/2400 moving, frozen finish/calculatedAt and processingPending=true. No worker/job/GPS metrics are promised.
4. With only Processing history, start a different run with new activity/operation UUIDs and sequence1: **201**. Confirm the prior run remains Processing with its same Version/totals/receipt. Repeat finish→start to retain at least3 Processing records and one active run; no pending cap is inferred.
5. With a new InProgress or Paused run already present, another distinct start:409 active_activity_exists. Old Processing history alone must never cause this conflict.
6. While the new run is active, exactly replay the old Start/Finish:200/202 with original snapshots/headers and no new state/Version/receipt. New mutations on old Processing remain409; foreign identifiers remain404.
7. Read owned details/history after a fresh host restart: all retained states, frozen pending durations, private filters/pagination. Existing105-row traversal/ties/cursor owner/filter/key-rotation cases remain required. No response exposes owner IDs or stored Version.
8. Repeat paused Finish and verify interval closure before the new start. Discard remains a pre-finish logical terminal transition that releases the active slot and retains all accepted facts.

No comparison of timestamps across separate runs is added. Per-run ordering,5-minute future tolerance, no offline age cutoff, microsecond identity, fraction accumulation and long-gap flag remain unchanged.

## Reliability and concurrency proof

Run R01–R12 in testing-strategy.md plus all revised A01–A36. At minimum:

-20 distinct starts across two hosts with Processing history produce one active winner,19 conflicts and no orphan candidate roots/receipts.20 exact retries converge on one accepted effect. Count retained history separately.
- Use explicit barriers for finish/start observations; a pre-Finish409 is valid, a fresh post-commit start may201, never two active. Rejected identifiers remain retryable. No sleep-induced race tests.
- Before-actual-Finish-commit fault leaves old active and blocks new start. After-actual-commit acknowledgment fault may503/abort yet permit new Start201; fresh-host old Finish replay202 leaves that new active unchanged. Preserve existing Start fault tests.
- Capture SQL metadata/EXPLAIN for active predicate and bounded history over representative active/Processing rows; no full interval/journal load, query writes or SQL leakage into production traces.
- Preserve signed-JWT trust/current eligibility matrix, strict binding, rate limits, shared Problem Details/code/header/one-write checks, actual exported trace privacy, permanent UUID/scoped operation identity, migration constraints and architecture graph tests.

## Evidence to record after implementation

Record fresh baseline/final exact commands and outcomes, actual migration ID/SQL/model review, previous-Activity upgrade and safe-Down tests, R01–R12 to concrete executed methods and retained A/FR/SC mappings. Update ADR0005 with real implementation review evidence while keeping Proposed until maintainers actually accept it. No previous task checkbox or passing baseline substitutes for revised-policy verification.

## Controlled release prerequisites

Regular index replacement can block writes. Drain activity writes on every host, apply reviewed migration explicitly, verify index/data, deploy the revised binary fleet, then resume writes. Do not claim mixed-version compatibility or zero downtime; old hosts retain the old blocking precheck. Startup never migrates. Prefer roll-forward recovery once valid new histories violate the old broader invariant.

Existing durable shared key ring/active+prior private-key certificates, rates, OIDC, retention/TLS/encryption and backup/restore requirements remain. No new environment setting or certificate/key rotation is needed for this change. This guide authorizes no production deployment, shared-database migration, live-provider change or data deletion.


## Revision implementation evidence — 2026-12-03

T001 initial attempt: restore passed, Release passed0warnings/0errors (0.91s). Full Debug discovered295 cases:160 passed,135 failed because the local Docker engine was not running; PostgreSQL collection construction failed before any database test could execute. This is an environment failure, not behavioral red for the policy revision. Local Docker startup and a fresh baseline rerun follow. Logs: /tmp/pace-004r-baseline-{restore,build,tests}.log.

Analysis remediation: T007 now explicitly requires the new migration to be present (fail before generation/pass afterward). T030 handles focused scenario/traceability checks; T031 owns one final full-solution restore/build/test run.

Docker was started locally and the unchanged pre-change binaries were rerun with `dotnet test --solution Pace.sln --configuration Debug --no-build`:295/295 passed,0failed/0skipped,70.858s (/tmp/pace-004r-baseline-retry.log). Historical migration sources/designers (excluding mutable current snapshot), package pins and all project references were hashed before production edits for final preservation verification. Existing real JWT/PostgreSQL/race/fault fixtures are reused. T001–T003 complete; no quality-checklist marker was changed.

Core TDD evidence: new coordinator case failed with active_activity_exists; both actual policy cases failed expected201/actual409; three migration cases failed because AllowMultipleProcessingActivities was absent; revised metadata case failed against the old predicate. Core change renamed the internal port/call/fakes/decorators to HasActiveAsync and narrowed the query/index to InProgress/Paused. Generated20261203205842_AllowMultipleProcessingActivities: Up/Down only replace the same named unique index predicate. Three real migration/Down cases passed (8.430s), including rollback of incompatible reversal and preservation of facts/index/history. Coordinator3/3 passed. Idempotent SQL reviewed at/tmp/pace-004r-review.sql; model tooling reports no drift. A solution-wide filtered run selected3 passing cases but returned tool exit8 because the architecture assembly had zero matching tests; project-specific targeted runs avoid that filter/tool issue.

Revised lifecycle4/4 and OpenAPI1/1 passed; the added policy-description assertion first failed before metadata was supplied. Two-host races9/9 passed (15.743s), including20 distinct/20 identical starts with3 retained Processing records and both Finish/Start observation orders. Actual before/after-Finish commit tests6/6 passed (12.304s), including running and paused finishes and preservation of the newer active run after old replay.

The complete activity integration selection passed104/104,0skips (49.440s; /tmp/pace-004r-activity-suite.log), including policy/migration/lifecycle/terminal/read/cursor/privacy/error/auth cases. The first compile of the new query assertion triggered xUnit2031; the assertion was corrected to Assert.Single's predicate overload before this successful run. Mixed history traversed109 owned rows (105 retained Discarded,3 Processing,1 active) across two hosts with default20, then1, then100 page sizes, comparing database UUID order and unchanged root/receipt snapshots. SQL capture confirmed HasActiveAsync's owner predicate includes InProgress/Paused and excludes Processing; history is one bounded root-only query. EXPLAIN ran owner/date and owner/status/date access over109-row owned mixed history; small-fixture sequential scans are allowed, not a capacity claim. Existing105 tied-row and certificate rotation tests remain in the suite.

No additional production correction was required by race/replay/fault tests: receipt-first recovery, original-Version writes, serializer contract and Domain state machine stayed intact. Documentation now describes the revised slot and conditional rollback. T031 owns the final full-solution run; T030 does not repeat it.


### Revision acceptance to executed tests

| Revision | Actual executed methods/classes |
| --- | --- |
| R01 | ActivityProcessingPolicyTests.Processing_history_allows_one_active_run_without_changing_accepted_facts; ActivityLifecycleEndpointTests.Offline_chain_preserves_timing_and_historical_receipts_after_finalization |
| R02 | ActivityLifecycleEndpointTests.Finish_or_discard_while_paused_closes_interval_and_freezes_totals; policy helper creates actual paused finishes |
| R03 | ActivityProcessingPolicyTests (3 pending+active), ActivityReadTests.Pending_details_and_status_filters_remain_frozen_and_reads_do_not_rewrite_the_active_run, ActivityHistoryCursorTests.Mixed_pending_discarded_and_active_history_traverses_once_with_default_and_changed_limits_across_hosts |
| R04 | Processing_history_allows_one_active_run_without_changing_accepted_facts (running/paused); ActivityPolicyMigrationTests direct duplicate-active23505; ActivityOperationCoordinatorTests.Processing_releases_the_slot_and_old_start_replay_cannot_replace_the_new_active_root |
| R05, R06 | ActivityRaceTests.Two_hosts_preserve_one_winner_and_recover_identical_receipts: added two20-request cases with retained3 Processing, one distinct/one identical; prior four cases remain |
| R07 | ActivityProcessingPolicyTests.Old_outcomes_replay_on_a_new_host_while_a_newer_run_is_active_and_foreign_targets_remain_private; coordinator case covers old Start/Finish/changed tuple while newer active; prior privacy/scope tests retained |
| R08 | ActivityRaceTests.Finish_start_observation_order_allows_explicit_retry_without_two_active_runs: both observations controlled by a test-only barrier, no sleeps; pre-finish409 then same IDs201 |
| R09, R10 | ActivityCommitUncertaintyTests.Finish_commit_uncertainty_preserves_slot_state_and_old_replay_cannot_change_the_new_run: four running/paused × before/after-actual-commit cases; two prior Start cases retained |
| R11, R12 | ActivityPolicyMigrationTests.Upgrade_preserves_facts_and_downgrade_is_transactional_and_data_preserving: compatible, multiple Processing, Processing+active. Prior Activity target then latest, snapshot equality, PostGIS, model, direct uniqueness, compatible Down/reapply, refused incompatible Down with revised index/history/facts retained |

Preserved A01–A36/FR001–FR030/SC001–SC013 remain mapped in testing-strategy.md and tasks.md. Concrete retained suites: StartActivityEndpointTests/ActivityBindingTests for A01/A03/A18/A20/A27; ActivityAuthorizationTests/FoundationTests plus current-athlete units for A02/A23/A28; ActivityLifecycleEndpointTests/Domain lifecycle units/policy tests for A04–A10/A14–A15/A19–A22; ActivityRaceTests/PrivacyScopeTests/coordinator units for A11–A17; ActivityReadTests/HistoryCursorTests/CursorIsolationTests/CursorKeyConfigurationTests for A21–A26; ActivityRateLimitTests/InfrastructureFailureTests/CommitUncertaintyTests/FinalAcceptanceTests for A29–A32; ActivityPersistenceTests.Revised_availability_and_mixed_history_are_owner_scoped_bounded_and_index_compatible and retained query tests for A33; PrivacyScopeTests/TraceRedactionTests for A34; ActivityOpenApiContractTests for A35; complete solution and architecture suites for A36. These mappings include existing implementation and actual new revision tests; no future-only requirement is counted as newly built.


### Final implementation validation — 2026-12-03

Commands executed from the repository root:

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

- Restore passed (all projects current); /tmp/pace-004r-final-restore.log.
- Release passed **0warnings/0errors**,0.99s; /tmp/pace-004r-final-build.log.
- Full Debug **316/316 passed,0failed,0skipped**,79.889s; /tmp/pace-004r-final-tests.log. This includes all existing SPEC001–003, shared error/security/privacy, architecture, Domain/Application and real PostgreSQL tests. Fresh pre-change baseline295/295;21 additional cases.
- Final idempotent migration script generated/reviewed (319lines) at/tmp/pace-004r-final-review.sql; final model check reports no changes since the last migration (/tmp/pace-004r-final-model.log). Both use Infrastructure as project/startup-project and design-only placeholder ConnectionStrings__Pace, without applying SQL to a database.
- New migration is **20261203205842_AllowMultipleProcessingActivities**. Its Up contains only transactional same-name index drop/create with the InProgress/Paused filter; Down restores the prior broader predicate and refuses incompatible data through PostgreSQL uniqueness, with full transaction rollback verified. No data rewrite or hidden automatic migration.
- SHA-256 verification preserved16 historical migration/package/project files byte-for-byte (all four old migrations/designers, Directory.Packages.props and all production/test project files). Current snapshot and the new migration/designer are the intentional migration changes. No package/project/reference addition; no Domain state machine or accepted-outcome/cursor version change.
- All32 revision tasks are complete with the evidence above. Original79 tasks/spec/contract evidence remain archived. The quality checklist stayed16/16 and was not modified by implementation. No .specify/extensions.yml exists; no pre/post implementation hook applies.

Local Docker was started solely to run disposable PostgreSQL tests. All migration upgrades/downgrades were confined to disposable test databases. No live OIDC provider, shared/production database, production cursor key/certificate store, image registry or deployment was changed. Operational release still requires reviewed SQL/write drain, the complete revised binary fleet and existing key/retention/TLS/backup prerequisites. ADR0005 remains **Proposed**; maintainer acceptance is not fabricated.
