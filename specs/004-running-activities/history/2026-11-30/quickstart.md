# SPEC-004 implementation validation guide

> **Revision notice — 2026-12-03:** This artifact records the previous Processing-blocking policy. It has not been regenerated or validated against the revised [specification](spec.md). See [revision impact](revision-2026-12-03.md). Previous completed tasks/test results are historical evidence.

Implementation validation guide for SPEC-004. The evidence section records executed local checks; deployment and maintainer ADR acceptance remain separate.

## Prerequisites and baseline

From repository root, use the pinned .NET10 SDK, Docker/PostGIS Testcontainers and existing external OIDC/Identity/Athlete setup. Automated tests use real signed-JWT discovery fixtures and disposable databases, not a live provider or production credentials. Establish a fresh pre-change baseline:

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

At final acceptance repeat all three commands and record actual counts/failures/warnings. Do not claim the historical SPEC-003201 passing tests as a new execution.

## Migration inspection

Set `ConnectionStrings__Pace` for disposable/local development only, following existing docs/environment-variables.md. Infrastructure remains both project and startup-project; EF does not need API/OIDC startup.

```sh
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

After implementation, expect one AddRunningActivities after AddAthleteProfiles, no historical edits/model drift. Review the partial non-terminal unique predicate, operation/sequence/open-pause unique indexes, restricted Activities-owned FKs and time/duration checks in data-model.md. Verify fresh and incremental upgrades preserve prior schemas/data/PostGIS. Apply explicitly to a disposable/local development database only:

```sh
dotnet tool run dotnet-ef database update --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

No startup migration, shared/production application or destructive Down is authorized by this guide. Production rollout applies approved SQL before enabling the new routes; binary rollback keeps additive data.

## Cursor key setup

Development uses a persisted local framework Data Protection key ring. Production reference deployment mounts a shared durable key-ring directory and approved protection certificate, with a stable environment-specific ApplicationName; configure Activities:Cursor options described in plan.md. Passwords come from a secret provider. No key/certificate is checked into source or image layers.

Automated tests inject a temporary shared ring/test certificate into two independent factories, including Production tests. Verify a page1 cursor on a second host and after restarting a host with the same ring; mismatched environment/owner/filter or tampering must be safe422. Retain keys/certificates needed by existing cursors, and configure prior private-key certificates through Activities:Cursor:PreviousDecryptionCertificates into UnprotectKeysWithAnyCertificate together with the active certificate. Prior certificates may be expired; keep private-key decryption capability rather than rejecting them by current validity dates. Test a new host with the new active protection certificate and configured old decryption certificate against both old-key and new-key cursors; leaving an old file unconfigured does not satisfy rotation. Do not treat a passing same-process test as durability evidence.

## HTTP smoke flow

Use the existing native Authorization Code with PKCE token flow. Register the local Identity and Athlete profile explicitly before activity use. Activity self operations require a trusted active local user/profile but no Identity endpoint scopes. Do not log tokens or complete private responses.

1. Generate device UUIDs for the run and each operation. POST /api/v1/activities with activityId, startedAtUtc, operationId, sequenceNumber1. Expect201/InProgress, Location, replay=false, no-store, original occurrence and12-field public snapshot with zero initial durations.
2. Repeat exactly:200, replay=true, same accepted snapshot/Location, no additional row/version. Try changed content under that operationId:409idempotency_conflict. A different activity while this one is non-terminal:409active_activity_exists.
3. Pause sequence2 at12:15 and resume3 at12:20 after a12:00 start. Read ongoing details with declared calculatedAt; reads do not mutate. Replaying pause2 after resume returns its original Paused snapshot, not a new transition.
4. Finish4 at12:45:202/Processing with2700elapsed,300paused,2400moving and processingPending=true. Replay finish retains its outcome. No job is claimed. Attempt another run:409 while Processing remains; no processor or public completion route exists in this feature.
5. Separately provision another eligible athlete or use a not-yet-finished run to test Discard:200/Discarded, pause closed if needed, no physical deletion, no resume/finish afterward. Starting a new run is then permitted.
6. Exercise gap/stale/conflicting-device sequences and boundary times from behavior.md. Exact accepted retries precede new state/time validation; missing predecessor and unknown old sequence are distinct409 outcomes. Nonzero finer-than-microsecond input422 is never rounded.
7. Read private details/history as owner, then as another athlete: foreign/absent identifier routes both404. History defaults20/max100 with status/date filters, protected cursor, no writes. Traverse105 stable records including ties exactly once; verify continuation on a new host.
8. Check invalid JWT401/challenge, inactive403, no profile404, semantic422, malformed400, media415, managed413, rate429/Retry-After, ordinary405/Allow, temporary DB503 and unknown500. All permitted bodies use one shared safe Problem Details document.

The provided twelve-to-forty-five-minute example is valid only when supplied as past or within allowed reception clock tolerance. Use controlled clocks in tests; do not submit example future timestamps against an unrelated real clock.

## Concurrency, failure and privacy proof

Run A01–A36 in testing-strategy.md. Require actual two-host barriers:20distinct starts,20exact retries, next-sequence competitors and different named pause-index ordering. Fresh contexts verify no orphan interval/journal/outcome. Simulate a transient failure after actual commit; identical resend must recover, without a hidden mutation retry. Verify root-only pause hydration under interleaved Resume.

Capture test SQL metadata/query plans to verify bounded owner/keyset access and matching indexes; production diagnostics stay redacted. Capture logs/traces with private sentinels, inspect generated OpenAPI against contracts, and run existing started/aborted/double-writer regressions. No claimed load/uptime SLA follows from these correctness tests.

## Evidence to record during implementation

Record fresh baseline/final commands and results, all A01–A36/FR001–FR030/SC001–SC013 mappings, migration SQL/model review, observed query plans, actual durable-key/restart tests and any unresolved defect/release prerequisite. Preserve ADR-0005 as Proposed until maintainers actually accept it. Prior proposed ADR states are unchanged. Retention/deletion, TLS/encryption and backup/restore policy remain production release inputs; no production deployment is part of implementation validation.

## Implementation evidence — 2026-11-30

Fresh baseline: `dotnet restore Pace.sln` passed; Release build passed with0warnings/0errors; full Debug baseline **201/201 passed**,0skips (22.728s). Existing production references/pins preserved. Initial resolver tests failed compilation before its implementation; nine new shared error tests failed before mappings; start and read endpoint tests failed before their routes existed.

Foundation/domain checkpoint:216/216 passed. Start checkpoint:217/217 passed. Full lifecycle/read/race checkpoint:240/240 passed,0skips (47.445s), including real two-host20-start/20-identical-request races and before/after-actual-commit transient faults with recovery on another host. Subsequent acceptance expansion covers transport, database constraints, history/cursors, exported trace privacy, OpenAPI and infrastructure failures; final evidence follows below.

Analysis remediations applied before implementation: receipt lookup precedes new-start sequence1 validation (same accepted key changed to2→409, unused key at2→422); raw oversized cursor400 is distinct from invalid protected token422; nonexpiring cursor key/certificate decryption retention made explicit.

Implementation consolidation: common required mutation fields and new-event rules use one ActivityOperationValidator plus typed named commands/handlers and ActivityOperationCoordinator, avoiding five identical validators. Domain lifecycle/timing/change-set tests share files and implemented the complete actual state machine; no future-success stubs or worker exist. Cursor provider uses the framework standalone DataProtectionProvider factory with lazy validated options so test/configuration overrides are honored; the active/prior certificate builder APIs are unchanged. macOS uses supported temporary default-key loading because EphemeralKeySet is unsupported there; Linux uses EphemeralKeySet.


## Final acceptance evidence

Validation uses the existing real signed-JWT/discovery fixtures and disposable PostGIS PostgreSQL containers. No fake authentication, EF InMemory, live OIDC provider, shared database or production key store is involved. Earlier meaningful failures included missing routes/mappings, unsupported macOS ephemeral certificate loading and raw span exception descriptions. These were corrected; privacy assertions inspect **exported** spans after the actual SafeActivityProcessor rather than pre-sanitization ActivityListener callbacks. The processor preserves Error status while clearing its raw description.

Execution consolidations from the planned file list:

- Domain enums, timing and interval-change records share ActivityStatus.cs/ActivityTimeRules.cs. The root exposes named lifecycle methods and a shared Apply implementation. CurrentAthleteIdentity shares its public resolver interface file.
- Application history records/ports share ActivityHistoryFilter.cs; query records and validators share their handler files. Required mutation rules share ActivityOperationValidator and ActivityOperationCoordinator; each action retains a named command/handler. No handler invokes another handler.
- Planned per-action/binding/offline/race/query test filenames are consolidated into the actual classes listed below. API-specific tests remain in IntegrationTests; UnitTests project references are unchanged. Consolidation does not replace actual PostgreSQL race/commit/cursor evidence.

| Acceptance | Executed test classes (paths under tests/Pace.IntegrationTests/Activities unless qualified) |
|---|---|
| A01, A03 | StartActivityEndpointTests; ActivityBindingTests; UnitTests/Activities/ActivityOperationCoordinatorTests |
| A02 | ActivityAuthorizationTests (all seven operations, real JWT, no Identity scopes); UnitTests/Athletes/CurrentAthleteResolverTests |
| A04, A05, A06, A07, A08 | ActivityLifecycleEndpointTests; UnitTests/Activities/ActivityLifecycleTests |
| A09, A10 | ActivityFinalAcceptanceTests terminal-state matrix (Processing/Completed/Discarded, all four mutations); ActivityLifecycleEndpointTests. Completed is a test-only retained future-processor fixture, not a production completion implementation. |
| A11, A12, A16 | ActivityRaceTests: two independent hosts, 20 distinct starts/20 identical starts/20 identical pauses/two distinct next-sequence pauses; ActivityInfrastructureFailureTests exercises named unique-constraint ordering. Fresh contexts count actual committed root/interval/receipt rows. |
| A13, A14, A17 | ActivityPrivacyScopeTests; ActivityLifecycleEndpointTests; StartActivityEndpointTests; UnitTests/Activities/ActivityOperationCoordinatorTests |
| A15 | ActivityLifecycleEndpointTests; ActivityBindingTests; UnitTests/Activities/ActivityOperationCoordinatorTests |
| A18, A20 | ActivityBindingTests; UnitTests/Activities/ActivityStartTests and ActivityLifecycleTests (exact 5-minute boundary, nonzero seventh fractional digit rejected, seventh zero/equivalent offsets accepted, fractional pauses summed before flooring) |
| A19 | ActivityPersistenceTests: no age cutoff, exactly24h not flagged and25h inter-event gap flagged; delayed lifecycle fixture |
| A21, A22 | ActivityReadTests; ActivityLifecycleEndpointTests terminal freeze and fresh host replay; ActivityRaceTests interleaved snapshot/read test verifies unchanged Version, reception and receipt count; Domain Observe clamps live observation. |
| A23 | ActivityAuthorizationTests; ActivityPrivacyScopeTests; ActivityFinalAcceptanceTests missing target before missing semantic fields |
| A24, A25 | ActivityHistoryCursorTests:105 tied-start retained rows,20 then17 page size, two hosts, exact PostgreSQL UUID order/no omissions; ActivityReadTests; ActivityFinalAcceptanceTests inclusive from/exclusive to, limit1/100 and equal-bound rejection |
| A26 | ActivityHistoryCursorTests; ActivityCursorIsolationTests; ActivityCursorKeyConfigurationTests (six invalid Production configurations, purpose/environment/version/shape, restart, active+expired-prior private-key certificate rotation with a newly generated encryption key) |
| A27 | ActivityBindingTests (strict local JSON binding/media-first, managed route413); ActivityReadTests strict query cases |
| A28 | ActivityFoundationTests; ActivityAuthorizationTests; existing shared ProblemDetails/auth/status/started/aborted tests, including SPEC002/003 regressions |
| A29 | ActivityRateLimitTests (mutation/read limits, lease Retry-After, no key reservation,405Allow/health), four positive-option cases; existing Identity/Athlete rate suites |
| A30 | ActivityInfrastructureFailureTests known/unknown constraint and wrapped transient faults; ActivityFinalAcceptanceTests real refused PostgreSQL repository/history connections |
| A31 | ActivityCommitUncertaintyTests: before commit rollback, after **actual commit** safe503, identical resend on a new host recovers the receipt; no hidden mutation retry |
| A32 | ActivityPersistenceTests direct checks/FK/JSON/version/model metadata; ActivityFinalAcceptanceTests independent database migrates through Athlete then Activity preserving a sentinel/PostGIS, rejects unknown materialized outcome version with safe500 and unchanged persisted receipt |
| A33 | ActivityPersistenceTests captures one bounded root-only history SELECT without journal/interval/N+1/write; ActivityRaceTests pauses after root hydration, commits Resume on another host, then proves stale Finish cannot overwrite or close the wrong interval; ActivityFinalAcceptanceTests EXPLAIN owner/date/status history queries over105 valid root summaries |
| A34 | ActivityPrivacyScopeTests actual exported trace/log sentinels (token, private time, SQL, password, raw exception); ActivityTraceRedactionTests regression |
| A35 | ActivityOpenApiContractTests parses generated document and static JSON-compatible YAML contract: seven operation IDs, exact response-status sets, strict required/property names,12 public fields, query/security/headers and no private fixture/ETag/completion paths |
| A36 | All three suites in Pace.sln, including ArchitectureTests layer/project/foreign-set rules and every prior SPEC001–003 regression |

FR001–FR030 and SC001–SC013 use the A-scenario mapping in testing-strategy.md and tasks.md. This table supplies the actual executed class names for that mapping; it does not assert a line-coverage percentage or capacity SLA.

Migration review: `20261201045341_AddRunningActivities` is the only additive migration after the three existing migrations. Reviewed idempotent SQL creates only activities-owned tables/checks/indexes/FKs for the new migration; no previous table alteration/drop, seed, extension or startup migration is introduced. Version is an application-managed concurrency token. CHECK constraints validate individual rows; arbitrary cross-row interval chronology is guaranteed through the Domain/transaction/CAS path, not a claimed SQL CHECK. The isolated upgrade test preserves prior schemas and a pre-upgrade sentinel plus PostGIS. EXPLAIN uses both planned history indexes for bounded owner/date and owner/status/date access over105 valid root summaries. These small-fixture plans demonstrate index compatibility, not production performance.

Container validation: `docker build -t pace-api:spec004-verify .` passed; a disposable `docker run --rm --entrypoint /bin/sh` check confirmed a non-root uid and writable persisted-key mount directory. `docker compose config --quiet` passed using disposable placeholder settings, without starting services. Docker ignores include private certificate bundles and local cursor keys. No image push or deployment occurred.

Production release inputs remain approved additive SQL rollout, externally provisioned private-key certificates/shared durable ring and retention/TLS/backup policy. ADR0005 remains **Proposed**, implementation reviewed2026-11-30; earlier ADR statuses are unchanged. Processing deliberately continues to occupy the single activity slot. Flutter/native UI, GPS, a completion worker and live-provider smoke tests are outside this implementation.


### Final commands and results

Executed on2026-11-30 (America/Mexico_City):

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

- Restore: passed, all projects current (`/tmp/pace-004-final-restore.log`).
- Final Release: passed, **0 warnings/0 errors**,0.66s (`/tmp/pace-004-final-build.log`).
- Final full Debug suite: **295/295 passed,0 failed,0 skipped**,65.779s (`/tmp/pace-004-final-tests.log`). Includes all previous SPEC001–003 tests, unit/architecture suites and real PostgreSQL integration cases. Baseline was201, so94 cases were added.
- Model drift: passed, “No changes have been made to the model since the last migration.” (`/tmp/pace-004-model-review.log`). The first standalone invocation omitted the required design-time connection variable and correctly failed configuration; rerunning with the design-only placeholder below succeeded. No database connection/update was performed by these tooling commands.

```sh
ConnectionStrings__Pace='Host=localhost;Database=pace_design_review;Username=review;Password=disposable' dotnet tool run dotnet-ef migrations has-pending-model-changes --no-build --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
ConnectionStrings__Pace='Host=localhost;Database=pace_design_review;Username=review;Password=disposable' dotnet tool run dotnet-ef migrations script --idempotent --no-build --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output /tmp/pace-004-final-migrations.sql
```

The generated294-line script was reviewed for additive scope and exact predicate/check/index/FK names; it was not applied to a shared database. Integration tests separately applied migrations only to disposable databases, including the105-root representative EXPLAIN test and explicit incremental-upgrade sentinel/PostGIS test. Local logs/SQL under/tmp are execution artifacts rather than committed secrets or required runtime files.

All79 implementation tasks are checked based on this evidence and the consolidation notes in tasks.md. The quality checklist remains16/16 and unchanged. No extension-hook file exists; no post-implementation hook applies. Remaining release review is operational provisioning/approval, not unimplemented SPEC-004 production behavior.
