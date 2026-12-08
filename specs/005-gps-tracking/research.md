# SPEC-005 research and decisions

**Date**: 2026-12-03. Phase0 design research only. Inspected the actual five-migration PACE solution, existing JWT/resolver/error/cursor/context facilities and accepted Q1=A/Q2=A. No production code, runtime test, migration or live service was changed. All design questions below are resolved.

## R1 — Public Activities access within the same transaction

**Decision**: Add Application.Activities.IActivityTrackingAccess with LockOwnedForTrackingAsync and ReadOwnedForTrackingAsync. Return only a plain ActivityTrackingSnapshot: ActivityId/AthleteId, CanReceiveNewPoints, CanCompleteUpload, StartedAtUtc/FinishedAtUtc and internal ActivityRevision. Its Infrastructure.Activities adapter alone reads Activities-owned rows. Tracking never reads RunningActivities/ActivityPauses sets or invokes an Activity handler.

Infrastructure.Tracking.EfTrackWriteExecutor owns one operation-local PaceDbContext and READ COMMITTED transaction. It constructor-injects the Activities public port and a scoped Infrastructure.Persistence.TrackingOperationContext also injected into the Activities adapter and Tracking repository. The executor binds its exact context/transaction to this scoped holder, calls the public guard (owner-filtered Activity SELECT FOR SHARE), then invokes the Application handler's plain asynchronous callback. All Tracking locks/queries/writes use that same context. The callback returns a typed Result<TrackWriteOutcome>; only the executor commits and returns success. Error result rolls back; exceptions dispose the transaction/context before recovery. Binding is cleared in finally. No static/AsyncLocal context, Service Locator, service-provider lookup, EF type in Application or concurrent/nested context use.

**Rationale**: The shared Activity row lock conflicts with ordinary lifecycle updates and lasts through the Tracking commit; a terminal update either commits first and is observed/rejected or waits for the eligible batch to commit. A separate-connection lease could lose its lock independently while a stale Tracking transaction commits. FOR KEY SHARE would not protect non-key status changes. This is an approved module contract sharing a physical transaction, not Tracking bypassing ownership.

**Alternatives considered**: A stale snapshot/recheck on a different transaction has a time-of-check gap. Loading foreign persistence from Tracking breaks ownership. A general ambient UnitOfWork/event bus or rewriting Activity handlers is unnecessary. The concrete executor provides demonstrable cross-module atomicity beyond EF's ordinary save boundary.

**Sources**: [PostgreSQL18 row locks](https://www.postgresql.org/docs/18/explicit-locking.html), [EF transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions). Application-port/context-holder design is the project-specific inference from those transaction constraints.

## R2 — Per-upload serialization and first-write creation

**Decision**: Lock order is Activity FOR SHARE → Tracking upload root FOR UPDATE → bounded points/gaps/receipts. Inside the same transaction insert a provisional Receiving root with INSERT ON CONFLICT(activity_id) DO NOTHING, then SELECT FOR UPDATE in a separate statement. First-writer waiters see the committed row under READ COMMITTED. No upload root is created by reads; failed writes roll back a newly inserted provisional root.

After the owned Activity guard, the Application callback validates static semantic input, passes its canonical request to LockOrCreateAsync (registering scoped immutable recovery evidence before Tracking SQL), obtains the locked upload, checks the immutable accepted receipt, and only for new operations applies current activity/upload eligibility, configured limits, time rules and Domain decisions. Returning an old accepted receipt performs no Tracking UPDATE. A root Guid Version is an additional concurrency token; all normal writes also hold the root lock. All root updates, points, gaps, memberships and accepted receipt commit together.

**Rationale**: Serialization handles different batch IDs and completion without insertion-after-completion or counters/gap lost updates, including initially absent uploads. Activity and Tracking lock order is consistent. Existing Activity writes never acquire Tracking locks and remain untouched.

**Alternatives considered**: Process locks fail across replicas. Creating an upload outside the transaction leaves failed-write debris. Unique indexes alone do not protect manifest verification/counters against unrelated batches. Serializable automatic retry can silently re-execute business decisions; no retry loop is introduced.

**Sources**: [PostgreSQL18 isolation](https://www.postgresql.org/docs/18/transaction-iso.html), [ON CONFLICT](https://www.postgresql.org/docs/18/sql-insert.html).

## R3 — Q1 memberships and typed semantic comparison

**Decision**: Batch identity is (activity_id,batch_id). Store immutable points once, first-accepting batch provenance, immutable batch acknowledgement fields and track_batch_points memberships for all recognized entries. Compare at most100 sequence-ordered point tuples through those memberships; no GPS JSON copy or hash-only identity. Equivalent JSON array/property order, numeric spelling, normalized offsets, null/omitted optional metadata and signed zero have canonical equality. Do not round coordinates.

Q1: a new batch with2 identical stored entries and3 new ones acknowledges5, adds3 points and5 memberships. An all-identical new batch is accepted while Receiving, adds no point and gets its own receipt. ReceivedPointCount increments by newly inserted points only. Original point reception/provenance is unchanged. Any conflicting existing tuple rejects the whole new batch. Exact same-batch replay returns its old count/alreadyProcessed=true without root timestamp/version/counter changes.

**Rationale**: Memberships preserve exact semantic identity despite point overlap and avoid duplicating sensitive coordinate payloads into receipts. The source's point.batch_id is first provenance, not exclusive membership. Dynamic time checks apply to genuinely new observations; known identical observations retain their accepted facts even after a later final interval classification.

**Alternatives considered**: Rejecting identical overlaps contradicts Q1. Hashing raw JSON produces lexical conflicts; a digest alone is not an exact tuple proof. A single owning batch_id cannot represent overlapping accepted batch contents. Recomputing an old acknowledgement from current totals changes its meaning.

## R4 — Bounded sparse gap index

**Decision**: Maintain maximal, disjoint inclusive missing intervals in tracking.track_missing_ranges under the upload lock. PK(activity_id,from_sequence), CHECK1<=from<=to. For <=100 new sequences load only their containing gaps (<=100) and root highest. Remove/split touched intervals and create gaps for extensions beyond highest; each batch produces bounded changes. No generate_series, route-wide LAG scan, all-point materialization or per-missing-number enumeration.

Read status fetches101 ordered gap rows, returns at most100 and flags truncation. Completion clips gaps to declared N and includes a trailing [highest+1,N] when applicable. It validates all gaps via existence plus root count/highest, never merely the returned prefix. At long.MaxValue, arithmetic is checked and endpoint increments occur only when ordering proves them safe.

**Rationale**: Sparse sequence1 followed by long.MaxValue needs one range, not billions of entries. Incremental gaps bound routine writes/status by input rather than retained route length. Same-transaction points/counters/gaps are one invariant.

**Alternatives considered**: A route-wide window scan is bounded in response only, not in work. A gap row per absent sequence is unbounded. A spatial/range GiST exclusion extension is unnecessary: Domain gap edits plus serialized root transactions enforce interval agreement; simple CHECK does not claim cross-row non-overlap against arbitrary SQL.

## R5 — Geographic persistence and precision

**Decision**: Reuse already pinned Npgsql NetTopologySuite support/UseNetTopologySuite and existing PostGIS. Persist location as geometry(Point,4326), X=longitude/Y=latitude, with altitude separate. Domain/Application use plain doubles/GeoCoordinate; only Infrastructure references NTS. Geometry is an intentional choice among the source's suggested mappings: current access is activity/sequence, not metric distance/proximity; it preserves raw angle coordinates without a geodetic interpretation step. Future processing may explicitly cast/transform as needed, outside SPEC005. No spatial GiST index.

Validate finite latitude[-90,90]/longitude[-180,180], finite altitude, finite nonnegative accuracy/speed and heading[0,360). Geometry is required, nonempty,2D Point/SRID4326. Optional floats use finite checks including rejection of NaN/Infinity; no scale typmod/rounding. Test Mexico City and coordinate bounds/round-trip, including signed-zero canonical equality and poles/dateline.

**Rationale**: Ordered route storage needs geographic meaning and exact input precision, not geography distance operations. Separate persistence rows prevent NTS coupling to inner layers. The source marks GEOGRAPHY columns as suggested; this approved mapping choice changes no business behavior.

**Alternatives considered**: geography(Point,4326) is also geospatial but adds no present query benefit. JSON on RunningActivity violates module/volume requirements. A new NTS package in Domain or a second PostGIS extension is unnecessary.

**Sources**: [Npgsql spatial mapping](https://www.npgsql.org/efcore/mapping/nts.html), [PostGIS Point coordinates](https://postgis.net/docs/ST_Point.html).

## R6 — Sequence neighbors and time precision

**Decision**: UTC DateTimeOffset, accepted UtcTicks divisible by10 (nonzero100ns remainder422, never rounded); retain fractional times and separate microsecond-normalized server reception. New points allow5seconds outside known activity bounds and5minutes ahead of reception, no offline age cutoff. Inside each batch sort by sequence and require nondecreasing observation times. Load existing exact positions and nearest predecessor/successor for requested sequences using bounded parameterized IN/unnest+LATERAL indexed probes; compare the combined candidate with Domain rules. Gaps do not block ingestion, contradictory neighbors do.

**Rationale**: Out-of-order arrival must not break acquisition chronology or precision after reload. The upload lock freezes other ingesters while neighbors are checked. No cross-run chronology is imposed; reported speed/paused observations are not moving-time evidence.

**Alternatives considered**: Arrival-time ordering or silently sorting by timestamp changes acquisition history. Checking only within a batch misses a gap filled with a contradictory timestamp. Fetching all prior points per write is unbounded.

**Sources**: [Npgsql time mapping](https://www.npgsql.org/doc/types/datetime.html), [PostgreSQL18 datetime](https://www.postgresql.org/docs/18/datatype-datetime.html).

## R7 — Q2 derived classification and frozen completion context

**Decision**: Raw observation facts, first reception, provenance and accepted batch acknowledgements remain immutable. Point retrieval adds timeClassification: PendingFinalInterval, WithinFinalInterval or OutsideFinalInterval. It is derived for <=500 returned points from owner-authorized activity bounds and5second tolerance; absent finish means PendingFinalInterval. The envelope/status includes classificationReference {startedAtUtc,finishedAtUtc,toleranceSeconds,isFinal}. No route-wide outside-count scan or unbounded classification array.

At track completion persist frozen final bounds/tolerance on the upload root, alongside its accepted manifest/outcome. Completed pages and future SPEC006 use those frozen bounds. Previously accepted points outside those final bounds remain in count/sequence verification and may complete; they are explicitly OutsideFinalInterval, never movement evidence. New observations outside already known boundaries still fail. Accepted identical points under another batch retain old facts; exact replay never acquires changed classification fields.

**Rationale**: Q2 preserves acknowledged observations without rewriting Activity or fabricating processing. WithinFinalInterval means only temporal inclusion, not GPS accuracy, lack of pauses or proof of valid running motion.

**Alternatives considered**: Mutating a quality flag in raw immutable point data or retroactively changing acknowledgements breaks retries. Rejecting complete upload for an old outlier contradicts Q2. Scanning/counting all outliers on routine status is unnecessary; pages expose classifications with bounded work.

## R8 — Constant-shape completion proof

**Decision**: Completion needs Processing, Receiving and a stable activity-scoped operation UUID plus expectedPointCount=lastSequenceNumber=N>=0. Under the same activity/upload locks verify unique received count=N, highest=N and no remaining gaps;0/0 requires zero points/highest/gaps. A mismatched stored set returns track_incomplete with bounded missing ranges; malformed manifest values422. Commit Completed, original completion time/count, semantic/outcome version1 and frozen bounds atomically. No point scan, Activity update or job publication.

Exact accepted completion ID/manifest replay returns its original4-field summary, even if later activity eligibility excludes a new write. A changed original ID payload or any new completion ID after finalization conflicts, including an otherwise identical manifest. Missing/invalid/rejected operations reserve no key. New batches after upload Completed conflict; known old batch replay remains read-only.

**Rationale**: With positive unique point sequences and the maintained gap invariant, count/highest/gap proof establishes exactly1..N. The root lock excludes concurrent insertions until commit; it also guarantees a completed dataset cannot subsequently gain points.

**Alternatives considered**: Highest alone mistakes a sparse upload for complete. A prefix of returned gap feedback does not prove whole-route continuity. Completing the Activity or fake-scheduling SPEC006 exceeds scope.

## R9 — Owned reads/cursors without state writes

**Decision**: EfTrackReadExecutor binds one read-only REPEATABLE READ context to the same scoped operation holder, calls Activities' nonlocking owned read contract and obtains Tracking root/gaps/page from one snapshot. Missing upload yields logical Receiving0/0/null times/empty gaps without insert. Cursor uses a plain Application port and API Data Protection with new purpose Pace.Tracking.PointCursor.v1, existing persisted key protection settings, owner+activity+last sequence, no page-size binding/expiry. Raw limit4096bytes400; invalid protected token422. Points default100/max500 and fetch limit+1; Receiving admits late lower sequences and promises no changing-data snapshot across requests.

**Rationale**: Root/gap/classification fields in one response must agree without creating business state; completed pages use frozen bounds. Reuse existing durable active+prior certificate decryption and cross-host keys without changing Activity cursor purpose or adding a new secret store.

**Existing-code integration**: ProtectedActivityHistoryCursorCodec currently privately creates its own standalone DataProtectionProvider and owns certificates. Extract only this provider/key-ring construction into an API-only concrete Security.CursorDataProtectionProvider singleton. Reuse existing Activities:Cursor settings/default directory/ApplicationName/certificate validation/loading exactly, and have both codecs request distinct purpose protectors from it. Preserve the old Activity v1 payload/purpose and test previously formatted tokens. Do not replace global IDataProtectionProvider or change authentication key infrastructure; no new tracking certificate/key settings.

**Alternatives considered**: Separate reads could combine a count before one commit with gaps after another. Ephemeral cursor keys break restart. An unprotected sequence token allows editing/cross-route reuse.

## R10 — One error writer with typed safe gap details

**Decision**: Extend Application.Common.ApplicationError with an optional plain ApplicationErrorDetails base value (default null preserves callers). Tracking defines TrackIncompleteDetails with bounded integer ranges/truncation and count/highest/declared count/last only. ApplicationResultMapper forwards this value to the existing ApiProblemResponder, which allows only the exact track_incomplete409/type pair and validates its100-range/safe-number shape before writing via the same IProblemDetailsService. Use one API-only ProblemExtensionMapper to normalize unsupported/corrupt detail pairs to500 before mapper Forbid/response changes, and defensively before responder writing; no object dictionary, reflection serializer or ProblemDetails type in inner layers.

Append explicit lowercase code mappings, including Validation/track_batch_too_large→413 with existing ErrorKind. Keep auth challenge/forbid, status pages,405Allow,429Retry-After, validation arrays, traceId/no-store and started/aborted guards. TrackingResultMapper maps only typed successful DTOs and delegates errors to the shared path.

**Rationale**: Existing error model only has validation failures and responder only emits validation extensions. The source requires structured missing ranges on a409; stuffing GPS JSON into messages or writing a separate Tracking error body violates consistency/privacy.

**Alternatives considered**: A second middleware, arbitrary ApplicationError dictionary or route-specific direct JSON writer weakens allowlisting and response ownership. An HTTP-specific missing-range result in Application breaks layer boundaries.

## R11 — Limits, privacy and observability

**Decision**: TrackingOptions.MaxBatchPoints100 within1–100; RequestBodyLimitBytes262144 within1024–1048576; MaxMissingRanges100 within1–100; WriteLockTimeoutSeconds5 within1–30. Fixed time tolerances remain contract defaults. API-local body binding enforces application/json and an actual byte cap, including chunked bodies; endpoint-managed limit and shared413 do not trust Content-Length alone. New tracking.mutation600/tracking.read120 permit defaults use existing window60/issuer+subject/zero-queue/error writer. Positive settings validated at startup; lowering max points applies to new batches after accepted-receipt lookup, while hard100/body syntax bounds remain transport limits.

Diagnostics expose safe operation outcome, point counts/gap counts, accepted/rejected/replay/incomplete/completed counters and latency. No coordinate/time arrays, tokens, connection/SQL/raw exception strings or activity/batch identifiers as metric labels. Keep existing SafeActivityProcessor and error logging; capture actual exported spans in tests.

**Rationale**: Legitimate backlogs may span windows with Retry-After and stable retry identities. Bounded body/range/lock limits prevent uncontrolled work; no distributed quota or throughput SLA is promised.

**Alternatives considered**: Global serializer changes regress earlier feature binding. Trusting Content-Length misses chunked limits. Unlimited offline bursts or high-cardinality precise-location metrics violate boundedness/privacy.

## R12 — Compatibility, migrations and delivery

**Decision**: Five Tracking tables and one AddGpsTracking migration after20261203205842_AllowMultipleProcessingActivities; same context/projects/pins/PostGIS extension. No foreign module FK/navigation or GPS collection on RunningActivity. Current spec/checklist/source unchanged. Proposed ADR0006 records transaction/membership/gap/geospatial decisions; prior ADRs retain statuses. Production provisioning/TLS/encryption/retention/deletion/backup remain release inputs.

**Rationale**: The project already references spatial support and all needed framework capabilities. Historical316-pass SPEC004 evidence is not a fresh baseline. Implement/tests later must prove first-row/activity/batch/completion races, replay/unknown commits and actual schema/point round-trip.

**Alternatives considered**: New production project/context, broker/cache, route worker, sharding, spatial proximity index or GPS metrics are unsupported scope. Editing old migrations helps only empty databases and invalidates deployed history. No production migration/test/deployment is performed during planning.
