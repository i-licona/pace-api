# Implementation Plan: SPEC-004 — Running Activities Management policy revision

**Branch**: `004-running-activities` is the feature identifier reported by setup; no Git branch was created. The workspace has no Git repository.
**Date**: 2026-12-03 | **Spec**: [spec.md](spec.md) | **Input**: [revised source](source-request-2026-12-03.md)
**Stage**: Phase0 research and Phase1 design complete. Revised task breakdown is available in [tasks.md](tasks.md); implementation and final verification completed2026-12-03:316/316 tests, Release0warnings/0errors; see [quickstart](quickstart.md). The planning phase itself performed no implementation.

## Summary

Revise the implemented SPEC-004 so only InProgress and Paused occupy an athlete's single active slot. Processing remains finished recording, pending future processing and immutable to new mobile lifecycle commands, but no longer prevents another run. Multiple Processing records may coexist with one active run. Preserve all seven existing endpoints, stable error codes, trusted owner resolution, timing rules and durable accepted outcomes.

The minimal production change renames the internal activity-availability query to HasActiveAsync, narrows its predicate, and replaces the existing unique partial index predicate through a new migration after AddRunningActivities. Keep the physical index name for exact constraint-recovery compatibility. No new state, API operation, package, project, context, worker, key format or outcome version is required. Existing Domain behavior already meets the revised per-run lifecycle.

## Technical Context

**Language/Version**: Existing C#/.NET10 targets; global.json selects Microsoft.Testing.Platform. Preserve SDK/target policy.
**Primary Dependencies**: Existing ASP.NET Core/JWT/OpenAPI and EF Core10.0.14, Npgsql/provider10.0.3, FluentValidation12.2.0, OpenTelemetry1.20.1. Keep Directory.Packages.props and all project references unchanged. Framework System.Text.Json/Data Protection remain API-owned.
**Storage**: Existing PostgreSQL18/PostGIS3.6, PaceDbContext and IDbContextFactory. Existing Activities root/pause/journal schema plus one new index-predicate migration; no table/column/backfill or cross-module FK. Existing shared persisted certificate-protected cursor key ring remains unchanged.
**Testing**: Existing xUnit v3, signed-JWT WebApplicationFactory and actual PostgreSQL Testcontainers; deterministic two-host barriers, before/after-real-commit fault injection, model/SQL/upgrade and architecture checks. Historical295/295 evidence is preserved under history/2026-11-30 and must be freshly re-established; it does not certify this revision.
**Target Platform**: Existing Linux containers and native Flutter contract. No Flutter application work or live OIDC provider configuration change.
**Project Type**: Existing versioned REST backend extension; seven operations under /api/v1/activities.
**Performance Goals**: Preserve bounded root reads, indexed active-owner existence, owner/status keyset history,100 returned/101 fetched max, no N+1/journal scan per mutation. Twenty-request races demonstrate correctness, not an invented latency/throughput SLA. Inspect query plans after the predicate change.
**Constraints**: Four production projects, transport-free inner layers, existing global error writer and Bearer trust, original-Version writes, permanent activity IDs and no accepted-receipt TTL. No blind retries, cross-run chronology restriction, implicit migrations, fake processing or data deletion.
**Scale/Scope**: At most one InProgress/Paused per athlete across instances; no pending-Processing-count limit. Retained runs/journal grow under existing storage operations; no new capacity promise or cleanup feature.

## Constitution Check

Pre-research: PASS. Post-design: PASS at design level. No constitutional exception/amendment. Executable quality gates remain implementation work.

| Principle | Pre/post-design evidence and required verification |
| --- | --- |
| I/IV — boundaries/simplicity | Same four projects/packages; narrow concrete port rename. No HTTP/JSON/EF references added to Domain/Application. Preserve existing architecture tests. |
| II/III — Domain/CQRS | Existing root lifecycle unchanged; start orchestration uses an explicit active predicate. Same named commands/queries and shared FluentValidation/coordinator. |
| V — integrity/ownership | Activities-only query/mapping; new transactional index migration; original migrations/data unchanged. Unique index remains final multi-host arbiter; EF Version and receipt transaction remain intact. |
| VI/XVI — HTTP/errors | Same versioned routes/DTOs/statuses, lowercase errors and single Problem Details writer; ordinary auth/status/rate failures keep their owning handlers and headers. |
| VII/IX — offline/reliability | Preserve occurrence times, scoped stable operation keys, receipt-first replay and no hidden retry. Extend actual Finish commit-uncertainty tests. |
| VIII/X — security/operations | Fresh eligibility before replay, owner-scoped records/history; no private diagnostics. Existing key/certificate requirements unchanged; planned migration has controlled lock/write-drain requirements. |
| XI/XII — tests/SDD | Revised requirements first; existing baseline plus R01–R12 acceptance below, real PostgreSQL tests, no passing-placeholder or EF InMemory substitution. |
| XIII/XIV — governance | Existing pins retained. ADR0005 remains Proposed with revised rationale; prior accepted/proposed ADRs unchanged. |

## Project Structure

### Documentation (this feature)

```text
specs/004-running-activities/
├── spec.md                         # revised approved behavior
├── source-request-2026-12-03.md     # verbatim latest input
├── revision-2026-12-03.md           # change history/handoff
├── plan.md                         # this revised plan
├── research.md                     # decisions and primary sources
├── data-model.md                   # complete retained model + migration delta
├── sequences.md                    # finish/start/replay/race diagrams
├── testing-strategy.md             # preserved A01–A36 + R01–R12
├── contracts/{openapi.yaml,behavior.md}
├── quickstart.md                   # runnable validation guide, not runtime certification
├── tasks.md                        #32 completed revision tasks; old tasks archived
└── history/2026-11-30/             # prior spec, plans, contracts, tasks and evidence
```

### Source Code (repository root)

| Existing path | Planned change |
| --- | --- |
| src/Pace.Domain/Activities/RunningActivity.cs | No lifecycle change; preserve pause closure, frozen timing and rejection of new mutations on Processing/Completed/Discarded. |
| src/Pace.Application/Activities/IActivityRepository.cs | Rename HasNonTerminalAsync to HasActiveAsync; same plain Result<bool> and cancellation contract. |
| src/Pace.Application/Activities/ActivityOperationCoordinator.cs | Use renamed query for a new start after accepted-receipt/UUID checks; keep ownership/replay/sequence/state ordering. |
| src/Pace.Infrastructure/Activities/EfActivityRepository.cs | HasActiveAsync filters only InProgress/Paused. Preserve receipt-first recovery and exact existing known-index name classification. |
| src/Pace.Infrastructure/Persistence/Configurations/RunningActivityConfiguration.cs | Keep ux_running_activities_nonterminal_athlete name; narrow filter to status IN ('InProgress','Paused'). |
| src/Pace.Infrastructure/Persistence/Migrations/ | New AllowMultipleProcessingActivities migration (tool-generated timestamp), designer and current snapshot; preserve all four existing migrations. |
| src/Pace.Api/Activities/ActivityOpenApi.cs | Change descriptive metadata only if needed to state active policy; no schema/security/header rewrite. |
| tests/Pace.UnitTests/Activities/ActivityOperationCoordinatorTests.cs | Rename fake port; test Processing is not active and historical replay wins before occupied-slot checks. |
| tests/Pace.IntegrationTests/Activities/ActivityLifecycleEndpointTests.cs | Replace post-finish409 expectation with201; test both paused/running finish branches, frozen receipts/new-run isolation. |
| tests/Pace.IntegrationTests/Activities/ActivityRaceTests.cs | Rename both decorators; add Processing-history and finish/start barriers, count active rows independently of retained history. |
| tests/Pace.IntegrationTests/Activities/ActivityPersistenceTests.cs, ActivityFinalAcceptanceTests.cs | New predicate/model/SQL/direct constraint and previous-Activity→revised migration upgrade; use expected migration IDs instead of old count4. |
| tests/Pace.IntegrationTests/Activities/ActivityCommitUncertaintyTests.cs | Add before/after-real-Finish-commit recovery followed by a different start and old finish replay on a new host. |
| tests/Pace.IntegrationTests/Activities/ActivityProcessingPolicyTests.cs | Focused revised-policy/history/owner/restart cases where existing files cannot express them cleanly. No new project/fixture auth scheme. |
| docs/activity-synchronization.md, architecture.md, database-migrations.md, README.md | Replace blocking policy and explain additive upgrade/roll-forward constraints. |
| docs/adr/0005-activity-lifecycle-replay.md and docs/adr/README.md | Proposed design updated in this phase; implementation review remains pending. |

**Structure Decision**: Evolve existing vertical slices. No new capability boundary or general policy framework. HasActiveAsync expresses the actual business question; the legacy physical index name remains documented to avoid unnecessary recovery-name churn.

## Dependency and integration analysis

Preserve ICurrentAthleteResolver in Application.Athletes: it composes current Identity and Athlete ports and returns trusted IdentityId/AthleteId. Activities must not query foreign sets or derive owner IDs from request/token claims. All operations, including replay, re-resolve current eligibility. No implicit registration or new OAuth scope; existing standards-based external OIDC/JWT Bearer validation and Flutter Authorization Code with S256 PKCE remain unchanged.

Domain owns each run's transitions/timing; availability across runs is the concrete Application query plus PostgreSQL unique predicate. Rename all HasNonTerminalAsync implementations/callers/fakes/decorators together; do not add a compatibility method whose name preserves the wrong meaning. Existing registration and context factory require no new lifetime or dependency. Same-named physical index means the save-conflict allowlist still maps its23505 to active_activity_exists; never translate unknown constraint names as business conflicts.

API retains shared ApplicationResultMapper/ApiProblemResponder/IProblemDetailsService, GlobalExceptionHandler, challenge/forbid/status-page/limiter ownership. No new middleware or endpoint catch blocks. Preserve401/403 WWW-Authenticate semantics,405 Allow,429 lease Retry-After and no double writes. Response fields/error codes/outcome versions are unchanged. Descriptions must explain that processingPending does not mean a scheduled job or occupied recording slot.

## Revised lifecycle and active-slot algorithm

1. Existing strict binding/auth/rate pipeline; handler resolves eligible trusted owner.
2. Identifier routes perform owner-scoped lookup before revealing accepted operation data. Static semantic validation precedes receipt lookup.
3. Read identity-scoped accepted operation. Equal tuple returns its frozen original outcome; changed activity/action/sequence/normalized occurrence returns idempotency_conflict. This remains before future/new-state/availability checks, even when a newer activity is active.
4. For a genuinely new start, validate new-event time and sequence1, check global UUID collision, then HasActiveAsync(owner.AthleteId) for InProgress/Paused only. Any number of Processing rows do not conflict.
5. Domain prepares one run; repository atomically saves root/interval effects/accepted outcome with original-Version comparison on mutations. Finish still transitions to Processing and freezes at occurrence; its commit removes that run from the active predicate without modifying any other run.
6. New pause/resume/finish/discard on Processing still conflicts. No MarkProcessed method, worker, cross-run timestamp ordering, overlapping-historical-time rejection or pending-Processing cap is added.

Chronology/precision remain per activity: microsecond-representable explicit-offset UTC inputs,5-minute future tolerance, no offline-age cutoff, gap>24h flag, exact fractional sum then flooring. Read observation=max(now,last occurrence); Processing/Completed freeze at finish, Discarded at discard. Starting another run cannot rewrite old root timestamps, receipts or processing status.

## Transactions and race recovery

Retain short READ COMMITTED transactions, one SaveChanges/commit for root+pause+receipt, original Guid Version and no automatic execution strategy/reapply. A losing known save disposes context/transaction, then fresh scoped receipt lookup recovers an exact replay or idempotency conflict before classifying the known race. Unexpected constraints remain500, recognized temporary dependency failures503, cancellation propagates. Do not infer rollback from a lost commit acknowledgment.

| Interleaving | Required outcome |
| --- | --- |
| Start precheck observes an active old run before Finish commits |409 active_activity_exists allowed; rejected IDs remain retryable after Finish. |
| Finish commits before a fresh start's availability check | New start may commit201; old Processing remains unchanged. |
| Several distinct starts after Finish | Exactly one active winner; unique predicate rejects the others, regardless of host. |
| Identical start retries with retained Processing history | One new root/receipt; other eligible exact outcomes replay. |
| Distinct next-sequence mutations on one active run | One accepted update; known losing Version/sequence/pause race409; no cross-run overwrite. |
| Finish committed but acknowledgment lost | Safe503/abort does not undo facts; a new run can start, and exact old Finish later replays202 without touching it. |
| Finish failed before commit | Old run remains active, blocking a different start; retry same unaccepted IDs after successful Finish. |

No claim that all concurrent finish/start requests must succeed. The observation order may produce conflict, and clients reconcile/retry explicitly.

## Database migration and deployment design

New logical migration: AllowMultipleProcessingActivities, after20261201045341_AddRunningActivities. Existing four migration sources/designers are immutable history. Update current mapping/snapshot only. Replace the legacy named unique index predicate from InProgress/Paused/Processing to InProgress/Paused using ordinary transactional drop/create of the same name; no data update, new column/table, event rewrite or outcome reserialization.

Use a controlled write-drained maintenance step: stop activity writes on every instance, review/apply the generated migration transaction, verify index definition and preserved data, deploy the revised binary on every instance, then resume writes. PostgreSQL regular index DDL is transactional and can lock writers; no zero-downtime guarantee or CONCURRENTLY outside-transaction migration is designed here. Source: [PostgreSQL18 CREATE INDEX](https://www.postgresql.org/docs/18/sql-createindex.html), [DROP INDEX](https://www.postgresql.org/docs/18/sql-dropindex.html).

Old binaries keep the old application precheck and would reject otherwise valid starts; do not serve a mixed fleet as a compliant deployment. Revised code against the old broad index also cannot meet the new contract; apply schema before enabling revised writes. API startup never migrates. Shared durable cursor keys/certificates are unchanged.

**Rollback**: Prefer data-preserving roll-forward. Reintroducing the old index is valid only if each athlete has at most one row among InProgress/Paused/Processing. Multiple Processing, or Processing plus an active run, violate that old rule. Under drained writes, inspect that condition before attempting Down; the stricter unique-index creation remains the final check. A failed reversal must roll back its whole transaction, leaving the revised index and migration history intact. Do not delete/discard/complete legitimate rows to force reversal. Binary rollback alone does not restore the old product policy and is not automatically safe/compliant. Test successful compatible reversal and non-destructive incompatible refusal on disposable databases only.

## History, response contracts and configuration

Preserve all12 public ActivityResponse fields,7 operations, first-start201/replay200, finish202 on first/replay, Location, Idempotency-Replayed and no-store. No new ETag/If-Match/304, public owner/version or new error code. History includes retained Processing plus the active run, exact status and [from,to) filters, defaults20/max100, descending start/id keyset, limit+1. No full-history load or cross-run repair on GET.

Cursor protection stays version1, owner/filter-bound (not page-size-bound),4096-byte input cap, raw oversize400 vs invalid protected422, persisted shared key ring, stable ApplicationName, active encryption+configured prior private-key decryption certificates. Do not rotate purpose, discard old keys or expire existing cursors because of this policy revision. Existing mutation600/read120 permit defaults and shared60-second configurable window/zero queue/issuer+subject partition remain. OIDC, container mounts and secrets require no new setting.

## Delivery checkpoints and task-generation handoff

This is dependency analysis, not a replacement tasks.md. The [revised tasks](tasks.md) cover **remaining revision work**. Previous79 completed tasks remain historical evidence; the revision does not recreate SPEC001–004.

| Order | Work and completion evidence |
| --- | --- |
|1 — Baseline and failing revision cases | Fresh restore/Release/all Debug baseline; add meaningful red finish→start/Processing+active tests and revised metadata expectation. Preserve existing assertions except directly superseded blocking claims. |
|2 — Active query | Port/coordinator/repository plus fake/decorator rename and narrowed predicate; receipt precedence and error contract unchanged. |
|3 — Schema | New predicate mapping and additive migration/snapshot; direct uniqueness, previous-Activity upgrade and safe reversal evidence. |
|4 — Cross-host reliability | R01–R12 including20-start races with Processing, fresh-host old replay, before/after-real-Finish commit faults and finish/start barrier tests. |
|5 — Contract/docs | Generated/static descriptions, mobile reconciliation, architecture/migration docs and proposed ADR aligned; no schema/header/status changes. |
|6 — Full verification | Revised A01–A36 and R01–R12, all previous feature suites, Release0warnings/errors, SQL/model/query plan review and honest evidence replacing the baseline record only after execution. |

## Complexity Tracking

No constitutional violation. The only schema delta is an existing index predicate; the internal query rename prevents misleading terminology. Existing focused repository and framework facilities suffice. No generalized multi-activity policy service, process lock, distributed coordinator, broker, new package or compensating cleanup is justified.

## Outputs and post-design review

Revised research, complete data model, behavior/OpenAPI contracts, sequence diagrams, testing strategy and quickstart are linked above. ADR0005 is revised while remaining Proposed. Historical artifacts preserve the previous policy and295-test evidence; tasks.md now contains32 completed revision tasks; its historical79 completed tasks remain archived. All planning questions resolved; no template placeholders or clarification blockers. Design constitution checks pass; runtime/migration/production approval are not asserted.


### Planning validation evidence — 2026-12-03

Document-only checks passed: mandatory plan sections, local design links and balanced code fences; seven unique OpenAPI operations,12 explicit ActivityResponse fields and107 resolved internal references. Public components, response-status sets and security definitions match the prior contract; only policy descriptions/document version change. The strategy retains36 A-scenarios and adds12 R-scenarios. SHA-256 comparison confirmed all224 existing source/test files outside build outputs were unchanged, including all migrations. Existing79 task markers were preserved in the archive as historical work; the subsequent speckit-tasks command generated a separate32-task pending revision breakdown. ADR0005 remains Proposed. No extension-hook file exists, so before/after-plan hooks are inapplicable.

These are artifact checks, not runtime tests, executed migration SQL, production provisioning, maintainer acceptance or a claim that the policy revision is implemented. The subsequent analysis and implementation workflows completed; runtime evidence is in quickstart.md.


### Implementation closure — 2026-12-03

The design was implemented without expanding production scope: HasActiveAsync and legacy named unique index now include only InProgress/Paused; migration20261203205842_AllowMultipleProcessingActivities was generated; per-run lifecycle/replay/history/auth/error behavior is preserved. Final solution verification316/316 and model-drift check passed. See quickstart.md for actual commands, failures corrected and scenario-to-test mapping. No deployment or maintainer ADR acceptance occurred.
