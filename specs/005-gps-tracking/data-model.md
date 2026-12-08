# SPEC-005 domain and persistence model

**Date**: 2026-12-03. Target design only. One AddGpsTracking migration after20261203205842_AllowMultipleProcessingActivities. Preserve five historical migrations, existing schemas/data/PostGIS and package/project graph. No Tracking foreign key/navigation to private Activities/Identity/Athletes models. Activity IDs/eligibility arrive through the approved public Activities contract.

## Domain and Application models

- GeoCoordinate: immutable plain double latitude/longitude; finite latitude[-90,90], longitude[-180,180]. Signed zero canonicalizes to0; no coordinate rounding. No NTS/geospatial framework type in Domain/Application.
- TrackPoint: immutable activity/sequence, GeoCoordinate, optional altitude/accuracy/speed/heading, normalized observation time and first reception/provenance in persistence. No mutable quality flag or calculated running metric.
- TrackBatch: client nonempty batch ID, activity,1–100 unique sequence-keyed point tuples sorted for semantic comparison; may span nonconsecutive/interleaved ranges. Null/omitted optional values are equivalent; basic finite/bounds rules are invariant.
- TrackUpload: small root with Receiving/Completed, unique point count/highest, original completion manifest/outcome/frozen bounds and Guid Version. No route-point collection or gap-history collection is loaded into the root. Domain methods accept only bounded current-batch existing tuples/neighbors/touched gap intervals and return candidate/change sets before mutation.
- MissingSequenceRange: immutable positive inclusive from/to, from<=to; maximal/disjoint among committed ranges for one upload. Sequence arithmetic is checked at long.MaxValue.
- CompletionManifest: activity-scoped nonempty operation ID, nonnegative Int64 expected/last, expected=last. N=0 is explicit empty route; otherwise exact1..N is required.
- TimeClassification: PendingFinalInterval / WithinFinalInterval / OutsideFinalInterval, derived against a declared/frozen activity interval and5s tolerance. It is not a raw observation, accuracy claim, pause classification or movement metric.

## tracking.track_uploads

| Column | Type | Rules |
| --- | --- | --- |
| activity_id | uuid | Nonempty PK pk_track_uploads; approved activity ID; no cross-module navigation/FK |
| status | varchar(9) | Exactly Receiving or Completed |
| received_point_count | bigint | >=0; number of unique persisted points, not memberships/ack counts |
| highest_received_sequence | bigint | >=0;0 iff point count0; >=received_point_count |
| last_received_at_utc | timestamptz nullable | Null iff no accepted point batches; actual latest new accepted batch reception, including all-identical new batches; exact replay never updates it |
| created_at_utc | timestamptz | First successful Tracking mutation reception; reads do not create a row |
| version | uuid | Nonempty application-generated Guid; IsConcurrencyToken/ValueGeneratedNever; changes once per new accepted batch/completion, never replay/read |
| completed_at_utc | timestamptz nullable | Present iff Completed; original accepted completion time |
| completion_operation_id | uuid nullable | Nonempty iff Completed; one accepted completion identity for this activity |
| expected_point_count | bigint nullable | Present iff Completed,>=0; equals accepted manifest last and received count |
| last_sequence_number | bigint nullable | Present iff Completed; equals expected count/highest;0 for empty |
| completion_semantic_version | smallint nullable |1 iff Completed, null while Receiving |
| completion_outcome_version | smallint nullable |1 iff Completed; unknown version fails safe500, never guessed success |
| final_started_at_utc | timestamptz nullable | Present iff Completed; immutable authorized activity start snapshot |
| final_finished_at_utc | timestamptz nullable | Present iff Completed; >=final start; acquired from Processing activity under guard |
| final_tolerance_seconds | integer nullable |5 iff Completed; frozen contextual classification policy |

Named checks: ck_track_uploads_id_version, ck_track_uploads_status, ck_track_uploads_counts, ck_track_uploads_reception, ck_track_uploads_completion. Completion check pairs all nullable completion fields, requires expected=last=received=highest and finish>=start. It cannot assert cross-table gap/point agreement; Domain plus serialized transaction establishes that fact. First root may be provisionally inserted inside a write transaction but must roll back on any rejected first write.

Receiving→Completed is the only new upload transition. Completed data does not accept new batches or completion IDs; original accepted receipts replay read-only. A batch accepted while Receiving can contain only identical existing points: counters/highest remain, batch/reception/Version advance once; original points do not change. Server wall clocks may move backwards; do not require reception timestamps to be monotonic across hosts.

## tracking.track_batches

| Column | Type | Rules |
| --- | --- | --- |
| activity_id, batch_id | uuid,uuid | Nonempty composite PK pk_track_batches; activity_id restricted FK to upload |
| point_count | integer |1–100; number of recognized unique entries in this batch, including identical old observations |
| first_sequence_number | bigint | >0; minimum recognized sequence |
| last_sequence_number | bigint | >=first; maximum, not a continuity claim |
| received_at_utc | timestamptz | First accepted batch reception; immutable |
| semantic_contract_version | smallint |1; retained typed point-tuple comparison |
| outcome_contract_version | smallint |1; retained acknowledgement decoder |
| status | varchar(8) | Exactly Accepted; no processing-job state |

Named checks: ck_track_batches_ids, ck_track_batches_count_range, ck_track_batches_versions_status. Frozen acknowledgement reconstructs activityId,batchId,acceptedPointCount,status from this immutable row; alreadyProcessed is false for new acceptance and true for exact replay. No serialized GPS JSON/hash-only cache or changing progress snapshot is stored as acknowledgement. Validate membership count/first/last/version during accepted-row decoding; corruption is unexpected500.

## tracking.track_points

| Column | Type | Rules |
| --- | --- | --- |
| activity_id, sequence_number | uuid,bigint | PK pk_track_points; activity nonempty, sequence>0; activity restricted FK to upload |
| location | geometry(Point,4326) | Required2D nonempty Point; X=longitude/Y=latitude; geographic coordinate bounds/finite values |
| altitude_meters | double precision nullable | Finite if supplied; negative altitude allowed |
| accuracy_meters | double precision nullable | Finite,>=0 if supplied; low quality not automatically discarded |
| speed_meters_per_second | double precision nullable | Finite,>=0 if supplied; not authoritative running speed |
| heading_degrees | double precision nullable | Finite,0<=value<360 if supplied |
| recorded_at_utc | timestamptz | Immutable normalized client observation, accepted microsecond precision |
| received_at_utc | timestamptz | Immutable first accepted server reception; not substituted for observation |
| first_batch_id | uuid | Nonempty immutable provenance; restricted composite FK(activity_id,first_batch_id)→track_batches |

Named checks: ck_track_points_id_sequence, ck_track_points_location, ck_track_points_metadata. Location typmod/point/srid/nonempty and X/Y ranges reject invalid geometry; optional numeric checks reject infinities and NaN (do not assume >=0 alone rejects NaN). Use explicit finite comparisons in reviewed SQL. No precision/scale typmod or distance computation. Infrastructure TrackPointRow alone has NTS Point; Domain has plain GeoCoordinate.

The composite PK supports exact lookups, predecessor/successor and activity-ordered retrieval. No spatial GiST/proximity/time-range index is planned without a measured required query. Existing PostGIS is reused; geometry versus suggested geography is justified in research.md R5. Values at±90/±180 and normal coordinates must round-trip numerically without axis swap. Raw point data is never UPDATEd by ingestion/completion/classification; logical dataset is immutable after upload completion.

## tracking.track_batch_points

| Column | Type | Rules |
| --- | --- | --- |
| activity_id,batch_id,sequence_number | uuid,uuid,bigint | Composite PK pk_track_batch_points; positive sequence/nonempty IDs |

Restricted FK(activity_id,batch_id)→track_batches; restricted FK(activity_id,sequence_number)→track_points. Batch prefix supports loading <=100 memberships/points for exact semantic comparison. First accepted point.batch provenance remains unchanged; multiple batches may recognize one point. Count/header/membership agreement is an application transaction invariant, not a claimed cross-row CHECK.

## tracking.track_missing_ranges

| Column | Type | Rules |
| --- | --- | --- |
| activity_id,from_sequence | uuid,bigint | PK pk_track_missing_ranges; restricted FK upload; nonempty activity,from>=1 |
| to_sequence | bigint | >=from; inclusive,<=upload highest under committed application invariant |

Named check ck_track_missing_ranges_bounds. Ranges are maximal/disjoint; their union is precisely missing integers in1..highest. No row per missing integer, generated series or route-wide routine window scan. No GiST/exclusion extension or claim that a simple CHECK forbids arbitrary-SQL overlapping gaps.

For <=100 new distinct sequences, load only the nearest gap at/below each point (top1 by from_sequence, then verify containment), deduplicate <=100 touched rows and split/remove them with Domain changes. If a new sequence exceeds current highest, create [oldHighest+1,newSequence-1] only if nonempty and advance highest. Sorted updates preserve maximal disjoint intervals without loading others. Inserted exact/overlap duplicates never alter gaps/counts. Endpoint +/-1 arithmetic is guarded before use at Int64 bounds.

## Canonical values and timestamp validation

Point identity within one activity/sequence is latitude/longitude, altitude/accuracy/speed/heading optional values and normalized recordedAtUtc. Reception, first batch, JSON spelling/order, trace IDs and later time classification are not semantic request fields. Compare all typed values after signed-zero/offset normalization; never rely on hash alone.

For new observations compare incoming sorted times with <=100 exact existing positions and <=200 nearest stored predecessor/successor results, using bounded indexed probes. Equality allowed; a contradiction rejects the whole batch. Check new point times against known start-5s/finish+5s and reception+5min. Old ordered uploads have no age cutoff. Accepted submicrosecond nonzero remainder is invalid, not rounded. New batches recognizing identical known points do not revalidate those immutable observations as newly recorded facts; new entries still undergo current bounds/neighbor checks.

## Q2 contextual projection and immutable completion

While finish is unknown, returned points are PendingFinalInterval. After a known final finish, each returned point is WithinFinalInterval or OutsideFinalInterval against declared start/finish+/-5s. Status/page classificationReference reports the exact bounds/tolerance/isFinal used; no unbounded route classification list/count is queried. Completed upload freezes those fields on the root for stable pages/future SPEC006.

Previously accepted observations outside those final bounds stay in points/memberships/count/highest/sequence proof. A complete manifest may finalize with them. Classification never mutates raw point metadata, receipt snapshots or Activity lifecycle, and WithinFinalInterval never asserts moving-time validity or good accuracy. New out-of-known-bounds observations are rejected instead.

## Transactions, lock ownership and read consistency

EfTrackWriteExecutor binds one context and READ COMMITTED transaction to scoped TrackingOperationContext, calls IActivityTrackingAccess.LockOwnedForTrackingAsync (Activities-owned adapter reads/locks only its Activity row), then runs the Application callback. The same context services Tracking upload lock, exact receipt, bounded existing points/neighbors/gaps and final writes. Callback static validation follows the owner guard; its canonical request is supplied to LockOrCreateAsync and registered as scoped recovery evidence before Tracking SQL. Executor kind/key alone is not a valid semantic payload. Before canonical registration, failures return owner/validation/lock/dependency errors and never invent successful replay. Order: Activity FOR SHARE → upload FOR UPDATE → child writes. Success is exposed only after executor commit; errors/throws roll back/dispose and clear scope before fresh recovery. Activity lock prevents concurrent lifecycle update until commit without changing Activity Version or adding GPS navigation.

EfTrackReadExecutor uses one read-only REPEATABLE READ transaction/context with Activities.ReadOwnedForTrackingAsync and Tracking root/gap/page queries. It inserts no root and obtains consistent count/gaps/classification within a response. No request-spanning snapshot promise during Receiving. Nested/concurrent operation-context use is rejected; no static/AsyncLocal context or new generic UnitOfWork abstraction.

## Completion proof and receipt recovery

Under locked state, require declared expected=last=N, received=N, highest=N and no gap;0/0 requires zero point state. Mismatch returns track_incomplete with first100 clipped gaps and optional trailing range to manifest end, plus explicit truncation and safe counts. Successful completion freezes root status/manifest/count/time/bounds/version in one commit. All batch receipts and points referenced by committed state are already part of serialized committed writes; no insertion can cross completion.

Known save-time races are handled only after failed context disposal. Recovery uses a fresh owned access/read operation and exact scoped immutable receipt first. Equal tuple replays; changed batch content→track_batch_conflict, changed accepted completion/new identity after closure→track_upload_already_completed. With no receipt, known root Version/lock/deadlock conflict→track_concurrency_conflict; named point-PK conflict with different stored tuple→track_point_conflict, equal tuples without receipt→track_concurrency_conflict (never synthesize success). Missing evidence after an otherwise impossible batch-key/membership conflict→internal_error. Unknown check/FK/constraint faults remain500; recognized Npgsql transient/connection/commit-ack failures503, no hidden retry. Cancellation propagates.

## Migration and retention

Create AddGpsTracking with five tables, named PK/check/restricted internal FKs and the listed B-tree prefixes only. Preserve existing five migrations/current shared schemas and reused PostGIS. No cross-module table/trigger/index change is needed for the Activity guard; normal Activity updates already conflict with its row lock. API startup never migrates.

Apply approved SQL explicitly before enabling tracking writes. Binary rollback retains Tracking data/receipts and does not restore a deleted upload; Down drops sensitive accepted history and is a separate destructive release decision, not an automatic rollback path. No batch/point/completion TTL or cleanup worker. Production deletion/retention policy must preserve safe duplicate recognition and requires separate review.

```mermaid
erDiagram
    TRACK_UPLOAD ||--o{ TRACK_BATCH : accepts
    TRACK_UPLOAD ||--o{ TRACK_POINT : owns
    TRACK_UPLOAD ||--o{ TRACK_MISSING_RANGE : tracks
    TRACK_BATCH ||--|{ TRACK_BATCH_POINT : recognizes
    TRACK_POINT ||--|{ TRACK_BATCH_POINT : appears_in
```

## Implementation refinement — FK support indexes (2026-12-06)

Retain EF's conventional B-tree indexes on track_points(activity_id,first_batch_id) and track_batch_points(activity_id,sequence_number). They support the two non-PK-prefix restricted foreign keys and avoid special provider/convention overrides. They do not introduce spatial/time/proximity queries or alter existing module indexes. All routine Tracking queries remain bounded as designed.
