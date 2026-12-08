# SPEC-005 HTTP, mobile and replay contract

**Date**: 2026-12-03. Target design; not implemented/runtime-certified by planning. [spec.md](../spec.md) and accepted Q1/Q2 govern behavior; [source request](../source-request.md) preserves supplied interface examples. Uppercase source codes/example HTTPS problem types are normalized to the existing snake_case/urn:pace:problem:<code> contract. Existing feature contracts remain unchanged.

## Four private operations

| Operation | Success | Semantics |
| --- | --- | --- |
| POST /api/v1/activities/{activityId}/track-points/batches |200| activityId,batchId,acceptedPointCount,status Accepted,alreadyProcessed. False for new accepted batch; true for exact stored replay. |
| GET /api/v1/activities/{activityId}/track/sync-status |200| activityId,uploadStatus,receivedPointCount,highestReceivedSequence,missingSequenceRanges,missingRangesTruncated,lastReceivedAtUtc,completedAtUtc,classificationReference. |
| POST /api/v1/activities/{activityId}/track/complete |200| activityId,uploadStatus Completed,receivedPointCount,completedAtUtc. Same4-field frozen summary on exact replay. |
| GET /api/v1/activities/{activityId}/track-points |200| activityId,items,nextCursor,hasMore,classificationReference. Items ordered sequence ASC. |

All success/error responses use Cache-Control:no-store. Successful mutations include Idempotency-Replayed:false/true; batch body alreadyProcessed agrees with the header and does not mean a GPS-processing job ran. No Location/job promise, ETag, If-Match,304 or public owner/internal Version. Four completion fields and five batch acknowledgement fields remain stable even when classification changes later.

Point input has sequenceNumber,latitude,longitude,recordedAtUtc plus optional altitudeMeters/accuracyMeters/speedMetersPerSecond/headingDegrees. Point response includes all8 fields (optional metadata null when absent) plus derived timeClassification. classificationReference is {startedAtUtc,finishedAtUtc,toleranceSeconds:5,isFinal}; finish null/isFinal false means final interval not yet known. Point classifications PendingFinalInterval/WithinFinalInterval/OutsideFinalInterval refer only to these bounds; none certifies motion, GPS quality or absence of pauses. Completed uploads use frozen final bounds; no raw point/receipt is changed by classification.

## Binding and validation precedence

1. Existing routing/authentication/rate/status pipeline owns HTTP trust/failures and relevant headers. application/json only on mutations, checked before parsing; wrong media415 even if malformed. Truly absent body400. Enforce endpoint-local actual byte limit for declared/chunked bodies; exceed→413 payload_too_large. No global serializer or earlier-feature binding changes.
2. Strict JSON objects only; reject root-null/nonobject, unknown/duplicate fields, wrong scalar/array/object types, malformed UUID representations, or invalid Int64 numeric representations400 invalid_request. Named required semantic omission/null/nonempty UUID/invalid rule is422. No client AthleteId/owner/server reception/version accepted. Optional metadata omitted/null are equal. UUID values normalize; accepted JSON lexical/numeric/offset/property/array order variation must not falsely conflict. Int64 fields must be exactly representable accepted integer JSON forms; no numeric rounding.
3. Resolve active local Identity/profile through ICurrentAthleteResolver; existing missing token401/challenge, disabled403, unregistered409, missing profile404. Owner-filter Activity before revealing any Tracking receipt/state or business validation. Syntax/media/body errors do not disclose Activity existence; otherwise absent/foreign identifiers are activity_not_found404.
4. Canonical basic validation establishes a valid typed request: batch nonempty/hard<=100, unique positive sequences, finite/ranged coordinates/metadata, explicit-offset valid microsecond instants; manifest nonempty operation UUID and nonnegative count=last. Coordinate defects→invalid_gps_coordinates; timestamp defects→invalid_gps_timestamp; other batch defects→invalid_track_batch. If mixed semantic defects occur, coordinate then timestamp then batch code priority, with all safe grouped field failures. Manifest/page/cursor defects use validation_error. Hard point-count overflow413 track_batch_too_large. Body cap remains transport-level even for replay.
5. Write executor begins the same guarded transaction, Activity FOR SHARE, then locks/creates the Tracking upload. Find accepted scoped batch/completion identity before new-write state/time/soft-limit checks. Equal original content→historical replay; changed batch→track_batch_conflict, changed completion→track_upload_already_completed. Replay still needs current eligible user and owned Activity, but does not insert points or require current new-write eligibility.
6. For a new operation, require Activity batch eligibility (InProgress/Paused/Processing), or completion eligibility (Processing), then upload Receiving. Activity rejection→invalid_activity_state409; upload already closed→track_upload_already_completed409. A new completion ID after closure conflicts even with an equal manifest; resend the original accepted ID.
7. New batch count above current MaxBatchPoints→track_batch_too_large413. Compare existing sequences: any changed point tuple→track_point_conflict409; identical existing points are recognized under Q1. Only genuinely new observations undergo current reception/boundary/neighbor checks. Check new times in sequence order: known predecessor/successor chronology and within start-5s/known finish+5s/reception+5min; equality allowed, no offline-age cutoff. Contradiction→invalid_gps_timestamp422. Metadata never implies distance/movement truth.
8. Completion verifies all unique points/whole manifest: count=highest=N, no gaps;0/0 only when empty. A mismatch→track_incomplete409 with bounded safe details; invalid shape/count!=last/negative input already422. Previously accepted out-of-final-period points remain included and classified, not rejected merely because of Q2.
9. Save all effects/commit, then acknowledge. Known races recover accepted immutable receipts only after transaction/context disposal. Unknown check/FK/constraint corruption500; recognized temporary database/commit-ack failure503. No blind retry or compensating delete. Cancellation/started-response handling stays shared; client resends the same identity to determine uncertain commitment.

## Exact overlap and canonical batch identity (Q1)

Scope (activityId,batchId); completion uses a separate (activityId,completionOperationId) scope. Same UUID across different owned activities or across batch/completion kinds is not a global collision or authority token. Within a batch compare its sequence-keyed sorted tuple set: latitude/longitude, optional altitude/accuracy/speed/heading and normalized recordedAtUtc. Reception, first batch, trace IDs and later classification are excluded. Optional null/omission and signed-zero spellings normalize; no coordinate rounding/hash-only proof.

A new batch with2 identical existing entries and3 genuinely new entries returns acceptedPointCount5 and inserts3 unique observations. Unique receivedPointCount increases by3. An all-identical new batch while Receiving receives its own accepted receipt/count and updates new-batch reception/version, but leaves all raw point/provenance facts and unique count unchanged. Duplicate sequences inside one batch are invalid even when equal; any conflicting existing entry rejects the entire batch including proposed new entries/receipt. Retry of the accepted batch returns original count/alreadyProcessed=true and changes nothing.

Once upload Completed, a new batch ID conflicts even if every entry equals old data. An exact old accepted batch ID still replays without insertion; current ownership/identity remain mandatory.

## Final-period contradictions and complete dataset (Q2)

An InProgress run may accept samples before Finish is synchronized. If a later Finish sets an earlier upper boundary, already accepted raw samples outside the final interval remain immutable and are marked OutsideFinalInterval in authorized point pages. Status exposes the classification reference; no unbounded array/whole-route outlier scan is returned. These samples still count toward the manifest and do not prevent completion when count/range/eligibility are otherwise valid. Future SPEC006 receives the completed dataset/frozen bounds and must not treat them as valid movement evidence merely because they were uploaded.

New out-of-known-bounds observations remain invalid. Recognizing identical old observations under a new Receiving batch does not reclassify them as newly recorded facts. Raw point values, original acknowledgement count/time and Activity lifecycle never change to repair the contradiction. Completing Tracking leaves RunningActivity Processing; it does not complete route processing or schedule a job.

## Sync status and bounded missing information

No upload record: Receiving,count0,highest0,empty missing ranges,truncated=false,lastReceivedAtUtc=null,completedAtUtc=null; no write. Final length is unknown while Receiving, even if there are no gaps through current highest. Completed empty upload is explicitly different: Completed,count0,highest0,completion time present and final reference frozen.

Missing ranges are sorted, disjoint, inclusive integers from1..highest for ordinary status. Return first100 (or lower configured cap), set missingRangesTruncated if more. For incomplete manifestN, use gaps within1..N and add trailing [highest+1,N] when N>highest. Count/max above declaredN is still incomplete even if no missing range exists; return actual/expected numbers rather than deleting extras. Truncated feedback never limits actual completion validation. Fill returned missing subsets and refresh for later gaps; no whole-route resend is required.

track_incomplete extensions are exactly: missingSequenceRanges (<=100 {from,to}), missingRangesTruncated, receivedPointCount,highestReceivedSequence,expectedPointCount,lastSequenceNumber. Safe integers only; no coordinates/timestamp payload, raw key or arbitrary serialized application object. All basic Problem Details/trace fields remain the shared contract.

## Retrieval and cursor

Only limit (default100,1–500) and cursor query parameters. Reject unknown/duplicate query names400, invalid limit422. Fetch limit+1 and return cursor from last returned sequence only when more exists. Cursor is protected owner+activity+position, max4096 UTF8 bytes, no expiry/page-size binding. Raw oversized400; empty/invalid/tampered/wrong-owner/wrong-activity/version/shape422 with safe cursor-field errors. Original Activity history cursor purpose is not reused or changed.

Under stable data, traverse every owned point once in sequence order across hosts/restart. Receiving uploads can gain lower sequence points after a page; restart/reconcile when needed. One response is snapshot-consistent across Activity reference, upload counters/gaps/page; no cross-request changing-data snapshot or unbounded export. All states may be read by their eligible owner, including retained Discarded data; new writes still follow eligibility. No public location sharing.

## Race and retry outcomes

- Lock order Activity shared then upload exclusive prevents a new batch from committing based only on pre-terminal eligibility. If tracking commits first, Activity update may follow; if terminal update commits first, new tracking write rejects. No Activity timing/Version update is made by Tracking.
- Different batches serialize on upload; identical point overlaps converge under Q1 and conflicting observations reject whole batches. Completion holding the same upload lock excludes later insertion; an arriving batch either commits before verification or sees Completed/conflicts afterward.
- Exact concurrent retries resolve one immutable receipt, no duplicate points or memberships. Root creation is transactional; failed first write/failed empty completion leaves no provisional row behind.
- On uncertainty, client retains original identity/content. A committed batch/completion remains recoverable on another host. No automatic new key, hidden re-execution or false rollback claim. All limited/rejected attempts reserve no accepted key.

## Privacy, rates and error compatibility

New tracking.mutation default600 and tracking.read120 per existing configured60s window, issuer+subject partition, zero queue, positive options. Retries consume permits.429 retains lease Retry-After; backoff can span multiple windows for a large backlog. HTTPS/deployment/TLS/retention/key policies remain constitutional prerequisites.

New codes: invalid_gps_coordinates422,invalid_gps_timestamp422,invalid_track_batch422,track_batch_too_large413,track_batch_conflict409,track_point_conflict409,track_upload_already_completed409,track_incomplete409,track_concurrency_conflict409. Reuse invalid_activity_state409 and all shared auth/profile/syntax/media/body/rate/dependency/unexpected codes. Preserve WWW-Authenticate on401 and applicable403, routing405Allow and the existing single-writer aborted/started safeguards. Unknown codes/details fail closed500.

Do not log point bodies, numeric coordinate/observation arrays, tokens, SQL/connections or raw exceptions. Aggregate count/outcome/latency telemetry has bounded operation/result labels only. Authorized success point pages include coordinates by definition; unauthorized/error/diagnostic output does not.
