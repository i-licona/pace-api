# Implementation Plan: SPEC-005 — GPS Tracking & Offline Synchronization

**Branch**: `005-gps-tracking` is the feature identifier reported by setup; no Git branch/repository was created.
**Date**: 2026-12-03 | **Spec**: [spec.md](spec.md) | **Source**: [source-request.md](source-request.md)
**Stage**: Implementation complete. T001–T059 verified; final494-test/Release/migration/contract evidence is in [implementation-evidence.md](implementation-evidence.md). No production deployment or shared-database migration performed.

## Summary

Extend the implemented PACE backend with four private GPS operations: atomic batch upload, bounded synchronization status, explicit manifest completion and ordered point retrieval. Reuse current signed-JWT trust, active Identity/Athlete resolution, error writer, .NET/PostgreSQL/PostGIS stack and five historical migrations. A new Tracking root serializes batches/completion; a public Activities access contract locks the owned Activity row in the **same** physical transaction, preventing stale terminal-state admission without Tracking querying/altering private Activities data.

Q1 is implemented in the design with immutable points and batch-to-point memberships: all recognized entries count in an acknowledgement, only newly inserted observations increase route count. Q2 uses derived bounded point-page classification against known/frozen final bounds; old acknowledged outliers remain in manifest verification and never become moving-time evidence. Incremental missing intervals make sparse progress bounded without loading the route. No GPS metrics, worker, event bus, mobile implementation or Activity lifecycle change.

## Technical Context

**Language/Version**: Existing C#/.NET10, nullable enabled, current global.json/Microsoft.Testing.Platform. Preserve target/SDK policy.
**Primary Dependencies**: Existing EF/ASP.NET Core/JWT/OpenAPI10.0.14, Npgsql/provider/spatial plugin10.0.3, FluentValidation12.2.0, OpenTelemetry1.20.1, framework Data Protection/System.Text.Json. No new production package/project; NTS remains Infrastructure-only.
**Storage**: Existing PostgreSQL18/PostGIS3.6, PaceDbContext/factory with UseNetTopologySuite already configured. Five new Tracking tables, geometry(Point,4326), B-tree owner-activity sequence keys and one additive AddGpsTracking migration after20261203205842_AllowMultipleProcessingActivities. No new extension, spatial GiST, partitioning or cross-module FK.
**Testing**: Existing xUnit v3, real PostGIS Testcontainers, signed-JWT WebApplicationFactory, race/fault/log/exported-span/key-ring fixtures and architecture suites. Historical SPEC004316-pass result is not a fresh SPEC005 baseline. Mandatory tests cover T01–T40 in testing-strategy.md plus all prior feature regressions.
**Target Platform**: Existing Linux containers, native Flutter client contract. OIDC Authorization Code+S256 PKCE unchanged; no Flutter/local SQLite/GPS acquisition code here.
**Project Type**: Versioned REST backend extension, four operations beneath /api/v1/activities/{activityId}.
**Performance Goals**: Batch<=100, page default100/max500/fetch501, missing feedback<=100/fetch101, <=100 existing positions/<=200 indexed neighbor results/<=100 touched gaps per batch, small root and immutable receipt. No whole-route routine load/missing-number enumeration or throughput/uptime SLA. Complete via maintained count/highest/gap proof, not point materialization.
**Constraints**: Private location by default; Domain/Application free of HTTP/JSON/EF/NTS/PostGIS/JWT types. Same transaction for owned Activity lock+Tracking commit. No hidden mutation retries, coordinate rounding/overwrite, raw GPS diagnostics, Tracking Activity UPDATE, scheduled processing claim or automatic migrations.
**Scale/Scope**: Long/sparse routes with positive Int64 acquisition sequences and out-of-order batches. One InProgress/Paused run under existing Activity policy, any retained Processing runs may independently synchronize. Limits protect request/range/lock work; no pending-run cap or distributed quota implied.

## Constitution Check

Pre-research gates PASS; post-design gates PASS at design level. No constitutional exception/amendment. Runtime and operational verification are later work.

| Principle | Design evidence and required enforcement |
| --- | --- |
| I/IV — boundaries/simplicity | Same four projects/pins; Tracking queries only its five sets. Approved Application.Activities port owns all foreign Activity reads/locks. No Service Locator/static ambient state/generic repository. |
| II/III — Domain/CQRS | Plain GeoCoordinate/TrackPoint/TrackBatch/small TrackUpload/gap change sets. Four named commands/queries; Domain decisions mapped by Application without referring to Application.Result or HTTP. |
| V — atomicity/ownership | Existing context, additive schema, original migrations unchanged. Activity shared lock and upload exclusive lock live in one transaction. Concrete scoped context holder/executor justified by cross-module atomicity, not a duplicate general UnitOfWork. |
| VI/XVI — HTTP/errors | Four documented versioned endpoints, explicit DTOs, one IProblemDetailsService writer. Typed allowlisted missing-gap error details extend the existing path instead of a second serializer/middleware. |
| VII/IX — offline/reliability | Stable activity-scoped batch/completion keys, durable memberships/receipts, out-of-order points/gaps, explicit whole-manifest completion, no blind reapply/fake job. |
| VIII/X — privacy/operations | Fresh existing eligibility and Activity ownership on every operation/replay; private point pages, protected cursors and no GPS-bearing logs/labels. Existing HTTPS/key/retention/TLS/backup requirements remain. |
| XI/XII — verification/SDD | Real infrastructure/race/actual-commit/restart/spatial tests and complete FR/SC/T mapping. Spec/checklist/source stay unchanged. This phase generates design only. |
| XIII/XIV — governance | Existing spatial plugin/framework capabilities suffice; ADR0006 records transaction/geospatial/membership/gap choices as Proposed. Prior ADR statuses unchanged. |

## Project Structure

### Documentation (this feature)

```text
specs/005-gps-tracking/
├── spec.md                      # approved Q1/Q2 requirements, unchanged
├── source-request.md            # original input, unchanged
├── checklists/requirements.md   #16/16 quality gate, unchanged
├── plan.md
├── research.md                  #12 decisions and primary sources
├── data-model.md                #5 tables, Domain values, bounded algorithms
├── sequences.md                 #batch/replay/eligibility/completion/Q2 diagrams
├── testing-strategy.md          #T01–T40/FR001–040/SC001–014 mapping
├── quickstart.md                #runnable validation guide, no implementation bodies
└── contracts/{openapi.yaml,behavior.md}
```

No tasks.md is created in this phase. [ADR0006](../../docs/adr/0006-tracking-ingestion-consistency.md) remains Proposed.

### Source Code (planned repository paths)

| Path | Responsibility |
| --- | --- |
| src/Pace.Domain/Tracking/{GeoCoordinate,TrackPoint,TrackBatch,TrackUpload,MissingSequenceRange,TrackActivityBounds,TrackChangeSet}.cs | Immutable raw values, Receiving/Completed transition, bounded complete-candidate/neighbor/gap decisions. No route collection or framework types. |
| src/Pace.Application/Activities/{IActivityTrackingAccess,ActivityTrackingSnapshot}.cs | Public approved owned-Activity read/locked-access contract; plain bounds and eligibility booleans, internal revision. |
| src/Pace.Application/Tracking/UploadTrackBatch/ | Command/validator/handler; canonical semantic batch and Domain changes inside executor callback. |
| src/Pace.Application/Tracking/CompleteTrackUpload/ | Command/validator/handler, manifest proof, immutable accepted summary. |
| src/Pace.Application/Tracking/{GetTrackSynchronizationStatus,GetActivityTrack}/ | Read-only queries/validators/handlers, plain snapshot/page DTOs. |
| src/Pace.Application/Tracking/{ITrackWriteExecutor,ITrackWriteRepository,ITrackReadExecutor,ITrackReadRepository,ITrackCursorCodec,TrackingErrors,TrackIncompleteDetails}.cs | Focused plain ports/outcomes; no EF/HTTP/JSON/Dapper/NTS/IQueryable or handler-to-handler calls. |
| src/Pace.Application/Common/ApplicationError.cs | Optional typed ApplicationErrorDetails base/default-null field for safe structured errors, preserving existing callers and ErrorKind taxonomy. |
| src/Pace.Infrastructure/Persistence/TrackingOperationContext.cs | Internal scoped context/transaction binding; no static/AsyncLocal/global locator/nested concurrent use. |
| src/Pace.Infrastructure/Activities/EfActivityTrackingAccess.cs | Implements public Activities port using bound same context; owner-filtered root SELECT FOR SHARE on writes, nonlocking read projection. Never updates Activity. |
| src/Pace.Infrastructure/Tracking/{EfTrackWriteExecutor,EfTrackWriteRepository,EfTrackReadExecutor,EfTrackReadRepository}.cs | Explicit transaction/snapshot/serialization, bounded SQL and immutable receipt recovery; accesses Tracking sets only. |
| src/Pace.Infrastructure/Tracking/Persistence/ | TrackPointRow with NTS only here; batch/member/gap persistence rows and typed receipt materialization. No raw GPS JSON cache. |
| src/Pace.Infrastructure/Persistence/Configurations/Tracking/ and Migrations/ | Five table mappings/named checks/FKs/keys, one AddGpsTracking migration/current snapshot. Reuse PostGIS/provider setup. |
| src/Pace.Api/Contracts/Tracking/ | Strict bounded request binding, explicit batch/completion/status/page/point/classification DTOs. |
| src/Pace.Api/Tracking/{TrackingOptions,TrackingConfiguration,TrackResultMapper,ProtectedTrackCursorCodec,TrackingOpenApi}.cs | Limits, success mapping, distinct-purpose cursor, document metadata. |
| src/Pace.Api/Security/CursorDataProtectionProvider.cs | Extract existing private standalone provider/certificate lifetime into one concrete API-only singleton; same existing settings/ring/discriminator/old purpose. |
| src/Pace.Api/Activities/{ProtectedActivityHistoryCursorCodec,ActivityCursorKeyConfiguration}.cs | Consume shared provider while preserving old payload/purpose/configuration/decryption. No global IDataProtectionProvider replacement. |
| src/Pace.Api/ErrorHandling/{ErrorCatalog,ApiProblemResponder,ApplicationResultMapper,ProblemExtensionMapper}.cs | Add exact codes and typed allowlisted409 gap details, same single writer/headers/guards; old detail-null behavior unchanged. |
| src/Pace.Api/{Program.cs,Endpoints/TrackingEndpoints.cs,Authentication/JwtBearerConfiguration.cs,Authentication/OpenApiSecurity.cs,RateLimiting/RateLimitingConfiguration.cs} | Four thin routes, tracking.self authenticated-user policy, two named rates, additive DI/OpenAPI. Preserve existing trust/writer pipeline. |
| src/Pace.Application/DependencyInjection.cs and src/Pace.Infrastructure/DependencyInjection.cs | Scoped handlers/ports/executors/context holder; same existing factory and TimeProvider. |
| tests/Pace.UnitTests/Tracking/ | Plain Domain and handler/canonical/manifest/gap/authorization tests with meaningful failures first. |
| tests/Pace.IntegrationTests/Tracking/ and Infrastructure/ | Actual PostGIS/JWT/binding/races/commit/cursor/spatial/error/privacy/upgrade/query-plan fixtures; test-only hooks absent from production/OpenAPI. |
| tests/Pace.ArchitectureTests/ | Module query/write restrictions, approved Activities contract, no inner EF/NTS/HTTP/JSON, no callback context escape. |
| docs/, README.md, .env.example | GPS queue/ack/gap/classification/release/rate/limit guidance; no mobile implementation or new production key secret. |

**Structure Decision**: Keep Activities as lifecycle owner and Tracking as separate ingestion/synchronization capability within the current modular solution. Shared physical transaction context is infrastructure plumbing behind explicit Application ports, not shared business persistence ownership.

## Dependency and transaction integration

Application handlers first resolve CurrentAthleteIdentity through existing Athletes/Identity ports (fresh admission, no implicit registration/scopes). ITrackWriteExecutor accepts owner,activityId,typed operation identity and a callback returning Result<TrackWriteOutcome>. Its Infrastructure implementation creates one context/READ COMMITTED transaction, binds it to injected TrackingOperationContext, asks public Activities.LockOwnedForTrackingAsync for a row-locked snapshot, then executes the Application callback. Callback uses only ITrackWriteRepository/plain Domain inputs. Repository stages Tracking changes only; executor saves/commits and returns success afterward. Errors roll back; all context binding is cleared/disposed before recovery. No EF types or infrastructure exceptions cross into Application expected-error handling. Executor input identity is operation kind/key, not proof that semantic payload is valid. After callback validation, LockOrCreateAsync receives the canonical Domain request and records immutable recovery evidence in the scoped operation context before any Tracking SQL. Failures before that registration cannot synthesize a receipt success: ordinary owner/static failures return404/422 and prewrite lock/dependency failures remain409/503; failures after registration use receipt-first recovery.

Activities adapter reads only its own root in the bound context. Snapshot exposes CanReceiveNewPoints for InProgress/Paused/Processing and CanCompleteUpload for Processing, not the full aggregate. It owner-filters before any Tracking disclosure and locks FOR SHARE, not FOR KEY SHARE. The lock blocks normal status updates but leaves Activity Version/start/finish/timing unchanged. Existing Activity handlers/repositories/schema need no lifecycle modification or reversed Tracking dependency. New eligibility is protected through the Tracking commit; account eligibility remains existing per-request admission, not a new distributed transaction with Identity administration.

Scoped holder is constructor-injected into executor, guard and repositories, bound to the exact operation owner/activity/mode, forbids nesting/concurrent callbacks and is empty outside executor lifetime. It is never registered as a global DbContext or static ambient scope. A separate-connection Activity lease is explicitly rejected. Design rationale is supported by [PostgreSQL18 row locking](https://www.postgresql.org/docs/18/explicit-locking.html); exact project-specific port/context composition is a design inference.

ITrackReadExecutor similarly creates one read-only REPEATABLE READ context, binds it, invokes Activities.ReadOwnedForTrackingAsync and executes plain read callbacks over Tracking. Response count/gaps/classification/page share one snapshot. No upload creation on GET, and no whole-route snapshot across requests while Receiving. Completed upload uses its frozen classification reference.

## Batch ingestion and durable replay algorithm

1. Existing Bearer/rate/local bounded binding; then fresh eligible athlete and owner Activity guard. After the owner guard, basic semantic validation inside the callback establishes <=100 unique positive sequence point tuples, finite/ranged metadata and exact UTC precision. Binding before the guard establishes shape only, not a private business-validation result. API/application validation exposes safe rule messages, no attempted coordinate payload.
2. Under Activity FOR SHARE, LockOrCreate upload: transactional INSERT ON CONFLICT DO NOTHING, then a fresh SELECT FOR UPDATE. No failed request leaves the provisional row. Always acquire Activity before upload; no Activity-update lock upgrade.
3. Read activity-scoped accepted batch. Validate stored semantic/outcome version/memberships. Exact sorted tuple equality returns frozen acknowledgement/alreadyProcessed=true without writes. Changed accepted content conflicts. Current authorization is never bypassed; historical replay bypasses new-write eligibility/soft size/future-time checks only.
4. New batch requires Activity CanReceiveNewPoints and upload Receiving; then configured soft batch limit. Load <=100 exact stored positions. Changed point at any existing sequence rejects the complete batch. Identical known points retain original raw metadata and are recognized, not inserted.
5. For genuinely new points, load bounded indexed neighbors and touched gap rows; validate known bounds +/-5s, future reception+5min, nondecreasing combined sequence times. Domain computes a complete root/point/gap/membership/receipt candidate before accepting mutation. No partial point acceptance or timestamp sorting.
6. Stage new batch row, only new point rows, every recognized membership, gap changes and new unique count/highest/reception/Version. One SaveChanges after provisional root SQL; one transaction commit. Response200 accepts the total batch membership count, not new insert count. All-identical new batch gets its own receipt but zero additional points; exact old retry advances nothing.
7. Same-root serialization handles independent overlapping batches/first-write races; named PK/FK/check constraints remain final guards. No received-point HTTP request per point, no route-wide loaded aggregate and no NTS value in a Domain/Application tuple.

Canonical input excludes first reception, trace, JSON spelling/order and later time classification. Compare typed values via memberships, no hash-only/raw JSON cache. Permanently retain accepted batches/memberships/completion identity for this feature.

## Gaps, chronology and manifest completion

Root count/highest plus maintained maximal missing intervals represent progress. For each bounded batch, split/remove only containing gaps or extend highest with new gaps; do not enumerate missing numbers or reconstruct all points. Status reads first101 ranges and emits<=100/truncated. A huge sparse Int64 sequence needs one range. Numeric endpoint arithmetic is guarded against overflow.

Inside a batch, sort by acquisition sequence, not timestamp. Exact existing values plus indexed nearest predecessor/successor around incoming sequences are enough to validate cross-batch chronology; adjacent new points also compare with each other. Query in batches using parameterized arrays/LATERAL probes, not one network roundtrip per point. No cross-run chronology/maximum offline-age rule. Paused samples never change lifecycle timing.

Completion takes the same Activity/upload locks, resolves original completion receipt first, then requires Processing+Receiving and expected=last=N>=0. Verify unique received=N,highest=N,no gaps;0/0 requires no points. Missing/extra/mismatched data returns track_incomplete409 with clipped bounded gaps/trailing manifest range and safe actual/expected counts, leaving Receiving/no accepted key. Full validation is independent of the feedback prefix.

Successful completion freezes manifest, original summary/time and Activity start/finish/tolerance on the root. New batches/completion IDs cannot change it. Exact accepted batch/completion replay remains historical, even if later Activity status would reject new writes. Complete Tracking never sets RunningActivity Completed or schedules SPEC006. Count/highest/gap and point membership agreement are serialized Domain/application invariants, not falsely claimed cross-table SQL CHECK guarantees.

## Q2 classification without rewriting accepted facts

Point pages append timeClassification derived for returned points only. Unknown finish→PendingFinalInterval; known/frozen finish→WithinFinalInterval or OutsideFinalInterval with5s tolerance. Status/page classificationReference exposes start/finish/tolerance/isFinal. No status-wide point scan, unbounded outlier array or per-point raw UPDATE. Completion freezes bounds so future processing and completed pages use the same reference.

Old points accepted before final Finish may be outside final bounds; retain them, classify and include their sequences in the verified manifest count. They alone do not block completion. New out-of-known-bounds observations still reject; old acknowledgement/canonical content never changes to include classification. WithinFinalInterval is only a time-bound statement, not validated movement, accuracy or pause exclusion.

## Errors, commit uncertainty and single-response ownership

ApplicationError gains an optional default-null plain ApplicationErrorDetails value. TrackIncompleteDetails contains only <=100 ordered integer ranges/truncated flag/count/highest/expected/last. API allowlists exact type+track_incomplete409, validates safe shape before writing and forwards via the existing ApplicationResultMapper→ApiProblemResponder→IProblemDetailsService. An API-only ProblemExtensionMapper normalizes unsupported/corrupt detail/code pairs to500 before mapper Forbid or any response change; the shared responder also uses this normalization before writing. No raw Application details object is serialized. No arbitrary dictionary/object reflection or separate Tracking error writer.

Add canonical mappings listed in contracts/behavior.md without changing ErrorKind or old mappings. Validation/track_batch_too_large maps413; invalid_gps_coordinates/invalid_gps_timestamp/invalid_track_batch422; known Tracking conflicts409. Existing ordinary401/403/404/405/413/415/429/500/503 owners/headers/started-aborted guards remain. TrackResultMapper owns successful DTOs/replay header only.

Write executor wraps the entire guarded lifetime. Known save failure disposes context/transaction first, then a fresh owned read checks scoped receipt: exact→replay, changed batch→track_batch_conflict, conflicting completion→track_upload_already_completed. Without receipt, exact known Version/SQL55P03 lock timeout/40P01 deadlock→track_concurrency_conflict; named point PK can classify different stored tuple→track_point_conflict, equal/no receipt→concurrency conflict. An impossible missing batch/membership receipt or unrelated constraint/check/FK remains500. Known transient connection/timeout/uncertain commit acknowledgement→503; no automatic candidate reapply or compensating deletion. Cancellation propagates to existing response-abort logic; resend original identity resolves actual commitment.

## History/cursor/key reuse and limits

Point retrieval is activity-scoped sequence ASC keyset, limit+1, default100/max500; safe opaque v1 token binds IdentityId/AthleteId/activity/lastSequence, not page size. Raw>4096bytes400; within-bound malformed/decryption/version/owner/activity/position errors422. No expiry, no cross-request Receiving snapshot. Exact existing Activity cursor format/purpose must remain usable.

Extract the existing Activity codec's standalone provider construction/certificate ownership into API-only Security.CursorDataProtectionProvider. Both codecs use that dedicated provider; Tracking purpose is Pace.Tracking.PointCursor.v1 and Activity purpose stays Pace.Activities.HistoryCursor.v1. Retain existing Activities:Cursor key path/default pace-activities directory, ApplicationName, active encryption/prior private-key decryption (including expired prior certificates), startup validation and macOS/Linux supported load flags. Do not replace global IDataProtectionProvider or duplicate auth key services. Test a legacy-formatted Activity token across the refactor plus existing old/new certificate rotation, and reject cross-purpose tokens.

| Setting | Default / validation |
| --- | --- |
| Tracking:MaxBatchPoints |100; integer1–100; applies to new batches after accepted receipt |
| Tracking:RequestBodyLimitBytes |262144;1024–1048576; actual byte limiter covers chunked requests |
| Tracking:MaxMissingRanges |100;1–100; hard response cap100 |
| Tracking:WriteLockTimeoutSeconds |5;1–30; SET LOCAL for guarded write transaction |
| RateLimiting:TrackingMutationPermits |600; positive; batch+completion share tracking.mutation |
| RateLimiting:TrackingReadPermits |120; positive; status+points share tracking.read |
| RateLimiting:WindowSeconds |Existing60, positive; zero queue/issuer+subject partition unchanged |
| Activities:Cursor:* |Existing durable key/certificate configuration reused; no new secret/purpose for old cursor |

Metrics counters/histograms cover accepted/rejected/replayed batches/unique inserted points, incomplete/completed uploads, latency/errors using bounded operation/outcome labels. No raw locations/arrays/tokens/SQL/connection/raw exceptions or activity/batch identity metric labels. This is instrumentation, not a production capacity SLA.

## Delivery checkpoints and task handoff

| Order | Independently reviewable outcome |
| --- | --- |
|1 — Baseline/boundaries/errors | Fresh restore/Release/full Debug, public Activities contract, same-context guard/holder, typed safe error details, forbidden-query architecture checks. |
|2 — Batch+Q1 | Domain values/precision/canonical identity, new Tracking tables/constraints, original immutable points and memberships, transactional Receiving/gap updates, actual coordinate round-trip and duplicate/race proof. |
|3 — Offline status/gaps | Reverse/interleaved batch arrivals, bounded initial/intermediate/huge gaps, owner/status snapshot, no-upload logical state/no writes. |
|4 — Manifest+Q2 | Processing-only exact/empty completion, count/highest/all-gap proof, frozen reference, late-final interval classifications and insertion/completion/terminal-state races. |
|5 — Retrieval/privacy | Four thin routes/metadata, sequence pages/cross-host durable cursor, safe body/rate/error/header/trace behavior, old Activity cursor and all earlier feature compatibility. |
|6 — Actual final verification | T01–T40/FR001–FR040/SC001–SC014 test evidence, additive SQL/model/upgrade review, full suites/Release and proposed ADR/docs matching reality. |

Generate tasks after planning; tests first in each slice, no passing stubs/in-memory persistence substitute. No new route is considered delivered before its owner/atomicity/idempotency/error protections exist. Technical plan does not certify implementation or authorize deployment.

## Deployment and migration compatibility

AddGpsTracking creates only Tracking tables/keys/checks/internal restricted FKs. Reuse current extension/provider; no existing Activity schema/index/lifecycle or historical migration edit. Generate/review idempotent SQL using Infrastructure project/startup-project, apply explicitly before exposing new writes and keep durable cursor keys as configured. API startup never migrates.

Binary rollback retains accepted Tracking history; executing destructive Down or deletion is a separate operational decision. Production HTTPS/encryption/location retention/deletion/backup/restore remain release inputs. No live external provider/client, key generation/rotation, shared database update, spatial metric processing or deployed worker is part of this phase.

## Complexity Tracking

No constitutional violation is introduced. The concrete Tracking executor/scoped context holder is justified by the mandated same-transaction Activity eligibility and Tracking commit, which a separate lease cannot guarantee; it is not a new general UnitOfWork framework. Memberships are necessary for Q1 exact overlap identity without GPS JSON duplication. Missing-range rows are necessary for bounded sparse progress rather than a route-wide scan. Separate NTS persistence rows preserve inner-layer independence. Existing framework/pinned packages suffice; no broker/cache/process lock/sharding/event-sourcing or speculative interfaces.

## Outputs and post-design review

[research.md](research.md), [data-model.md](data-model.md), [behavior contract](contracts/behavior.md), [OpenAPI](contracts/openapi.yaml), [sequences.md](sequences.md), [testing strategy](testing-strategy.md), [quickstart.md](quickstart.md), [proposed ADR0006](../../docs/adr/0006-tracking-ingestion-consistency.md). No unresolved design clarification remains. Constitution gates pass at design level; runtime, operational provisioning and maintainer acceptance are not asserted. Next command after document checks: `$speckit-tasks`.


### Design validation evidence — 2026-12-03

Document-only checks passed: required plan sections, local links and balanced diagram fences; four unique operations,13 schemas and76 resolved internal OpenAPI references; fixed batch100/page500/gap100 hard caps and five-field batch/four-field completion acknowledgements. Forty acceptance scenarios map all40 functional requirements and14 measurable outcomes. SHA-256 comparison preserved234 source/test/pin/constitution/spec/source-request/checklist files. The16/16 quality checklist remained unchanged. No tasks.md was created; no production source/migration/test was executed. The workspace has no Git repository; setup's005-gps-tracking is a feature identifier, not a created branch. No .specify/extensions.yml exists, so before/after-plan hooks are inapplicable.

Post-design constitution review passes by design: public Activities ownership boundary plus same transaction, scoped explicit context lifetime, bounded Tracking-only stores, immutable raw observations/receipts, typed allowlisted error details and unchanged global error/auth/cursor contracts. Actual lock/commit/geospatial/first-row/legacy-cursor/metadata/runtime checks remain required implementation work. ADR0006 stays Proposed; no maintainer acceptance or production rollout is asserted. Next: `$speckit-tasks`.

## Implementation refinement (2026-12-06)

The additive migration retains two standard EF FK-support B-tree indexes: point(activity_id,first_batch_id) and membership(activity_id,sequence_number), now listed in data-model.md. These support restricted internal references and keep the standard EF model consistent; no custom global index convention, spatial/time index or existing schema/index change is introduced.

### Existing-root replay refinement (2026-12-07)

LockOrCreate first selects/locks an existing upload. Existing receipts therefore replay without any Tracking DML. When absent, retain INSERT ON CONFLICT DO NOTHING followed by a fresh FOR UPDATE SELECT for safe concurrent first-row creation. Canonical recovery evidence is still registered before the first Tracking SQL; lock order and the same transaction remain unchanged.
