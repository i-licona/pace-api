# SPEC-005 implementation evidence

Date: 2026-12-04. In progress; no production deployment or database migration performed.

## Baseline (T001)

- `dotnet restore Pace.sln`: passed, existing packages up to date.
- `dotnet build Pace.sln --configuration Release --no-restore`: passed, zero warnings/errors.
- `dotnet test --solution Pace.sln --configuration Debug`: passed:316 succeeded,0 failed,0 skipped;1m24.536s. Unit655ms, Architecture737ms, Integration1m24.320s.
- SDK10.0.403, runtime10.0.14; Docker29.9.2 available. Existing Testcontainers PostgreSQL18/PostGIS3.6 image is used.
- requirements.md:16/16 checked; unchanged. No extension hooks configured. No Git repository was initialized.

## Analysis refinements

Implementation incorporates explicit Application unit coverage, confines HTTP binding to shape/transport limits before owned validation, and records evidence here with a link from quickstart.md. Approved spec/source/checklist remain unchanged.

## Foundation verification (2026-12-06)

- Error mapping TDD:9 cases initially failed (500 instead of required422/413/409); the same9 passed after mappings.
- Focused Tracking integration suite:16/16 passed (11.256s), including real FOR SHARE blocking a normal non-key Activity UPDATE, current-transaction identity, unchanged persisted Activity, foreign ownership, cancellation, single response write and unsafe details normalized before Forbid.
- Architecture suite:12/12 passed, including Tracking inner-layer/spatial/foreign aggregate guards.
- TrackingRaceGate and TrackingFaultInterceptor provide deterministic boundary pauses and before/after actual commit fault injection; full Tracking executor/receipt use remains pending US1.
- No Tracking routes or migration have been introduced yet.

- Tracking configuration TDD:8 invalid-bound cases first failed because the host accepted them, then the expanded focused suite passed24/24 (10.083s). Limits are validated on startup;600/120 named policies and tracking.self reuse existing trust/partition/response handling.
- Public Activities contract, owned snapshot and focused plain Tracking read/write ports are implemented without HTTP/EF/NTS types. Operation scope uses explicit binding and synchronization to reject competing bindings.

## Foundation checkpoint

- Release build after all foundation contracts/adapters: passed,0 warnings/0 errors.
- Full Debug regression after foundation changes:342/342 succeeded,0 failed/0 skipped;1m29.505s (Integration1m28.842s).
- T001–T009 complete. T002 reuses existing ActivitySqlCapture/exported trace/certificate/signed-host fixtures rather than duplicating them; TrackingRaceGate supports read/write snapshot boundaries and TrackingFaultInterceptor distinguishes actual commit from rollback.
- Tracking routes/schema/receipts and US1 onward remain pending.

## US1 focused evidence (2026-12-06)

- Domain/Application Tracking unit tests:28/28 passed (1.602s), covering canonical tuples, precision, bounds, Q1, sparse Int64 ranges, chronology, old-outlier recognition and handler admission/replay/no-stage/cancellation order.
- Tracking integration suite:38/38 passed (17.136s) before the added20-request first-root concurrency case; full regression including that case is running.
- Spatial tests persist100 observations including±90/±180 and original decimal coordinates, verify ST_NDims=2/SRID4326, immutable first-batch provenance across all-overlap acceptance and zero Version/reception advance on exact replay.
- Before/after actual commit fault tests recover exactly one batch/point/membership on independent-host explicit retry. Before commit returns503 without accepted effect; after commit recovers retained receipt.
- Invalid syntax/coordinates and101-point rejection preserve absent root/key; repaired requests reuse the same rejected batch key. Foreign and absent targets return the same404 before business validation.
- New AddGpsTracking migration plus current model snapshot generated; idempotent SQL reviewed at /tmp/pace-005-review.sql. Pending-model check passes. All10 historical migration source/designer files retain original SHA256 values. Two EF internal-FK support indexes are documented in plan/data-model.
- Existing Activity OpenAPI regression test now isolates its seven promised lifecycle operations while rejecting paths outside the combined SPEC004/SPEC005 contracts; all original lifecycle schema/status/header comparisons remain.

- Full US1 regression:385/385 passed,0 failed/0 skipped (1m31.325s); includes20 identical first batches with one accepted batch/point/membership. An earlier run detected three legacy test factories missing UseNetTopologySuite; their provider configuration now matches production, without weakening assertions.
- SQL/model review confirms only five new Tracking tables, restricted internal FKs and documented B-tree support; no old table/index/migration changed.

- Final US1 validation additions:12/12 request-validation integration cases passed (12.209s), including declared/undeclared Content-Length (chunked)413 with same-key repair, anonymous401/challenge, disabled403, missing profile404 and unregistered409, without Tracking writes.
- T010–T025 marked complete after the full385-pass regression and focused additions. US1 is the ingestion increment only; SPEC005 is not complete.

## US2 focused evidence (2026-12-06)

- Three status acceptance tests initially failed404 before implementation, then passed3/3 after the read-only query was added.
- Expanded Tracking integration suite:47/47 passed (19.464s), including1–1000 reverse batches/repair/restart with a newer active run unchanged,200 gaps truncated100 and exposed after repair, sparse long.MaxValue, empty write-free logical status and a deterministic concurrent Finish+upload snapshot.
- The snapshot barrier pauses after the Activity read and before root retrieval; another request finishes the run and inserts the next point. The paused response retains old count/final-reference together; the next read observes both committed changes. No sleeps trigger races.
- Status uses only route UUID syntax/owned lookup, so no redundant semantic validator was introduced. Domain/Application gap feedback and no-row behavior also have unit tests.

- Expanded Domain/Application Tracking unit suite:31/31 passed (1.157s), including status cap+1 and no-gap-query on an absent upload. Architecture checkpoint follows before US3.

- US2 architecture checkpoint (2026-12-07):12/12 passed (915ms). T026–T030 complete; US3 race/recovery verification now underway.

## US3 verification (2026-12-07)

- Replay-without-DML test first failed on INSERT ON CONFLICT DO NOTHING. Existing roots are now selected/locked first; only absent roots use INSERT ON CONFLICT followed by a fresh lock SELECT. The same transaction/lock order and registered canonical evidence are preserved.
- Tracking integration suite expanded to58/58 passed, including20 disjoint,20 identical-point/different-ID and20 conflicting-point submissions across independent hosts; terminal-first Discard denies new ingestion without provisional state; real guard lock timeout409 permits same-key retry.
- Exact replay survives lower soft limits, canonical numeric/offset/null spelling and reordered points. Changed sequence/coordinate/time/metadata conflicts. Corrupt membership counts and unknown retained outcome versions fail500. Cancellation during Save rolls back provisional root/children, then explicit retry has one effect. A real refused database connection returns safe503.

- Final US3 integration suite:67/67 passed. Added explicit Version/deadlock/unknown unique/FK/CHECK/batch-member-receipt mappings and actual pg_terminate_backend of the guard connection:503 with no provisional root, then one successful explicit retry.
- The impossible named point-PK failure with no stored point first failed the expected500 check; recovery now fails closed instead of assuming a409 race. Other known constraint/race mappings passed without blind retries; fault interceptors fire only once and rejected keys are reusable.

- US3 checkpoint:Release build passed,0 warnings/0 errors. T031–T034 complete; full manifest completion is next.
