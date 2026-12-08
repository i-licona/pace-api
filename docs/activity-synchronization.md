# Mobile activity synchronization

Activity endpoints reuse the existing trusted user access token from Authorization Code + S256 PKCE. The identity must be active and explicitly registered with an Athlete profile. These private operations require no new provider scopes and accept no client owner ID.

Create the activity UUID and each operation UUID once on the device. Keep each operation's original payload and timestamp in the local queue. Start uses sequence1; pause/resume/finish/discard use exactly the next positive sequence for that activity. Every write body is application/json; operationId in the body is sufficient. An Idempotency-Key header does not override it, and no If-Match is required.

Send queued operations in order. The server retains original UTC-normalized occurrence and independent reception time. Accepted times have microsecond precision; a nonzero seventh fractional digit is422 rather than silently rounded. Explicit offsets are accepted and normalize to one semantic instant. More than5minutes ahead of server reception is rejected; ordered old events have no offline-age cutoff. An inter-event gap over24hours is retained and flagged, not truncated or automatically finalized.

First start returns201 and Location; its exact retry returns200. Pause/resume/discard return200. Finish returns202 Processing, including on replay. All successful mutations include Idempotency-Replayed:false/true and no-store. Replayed bodies are the original historical snapshot, including lastSequenceNumber/calculatedAtUtc; do not overwrite newer local state with an older receipt. GET the owned activity when current state is needed.

A12:00 start,12:15 pause,12:20 resume and12:45 finish yield2700elapsed/300paused/2400moving seconds even when sent later. Sum fractional pauses before truncating seconds; presented elapsed=paused+moving. A finish/discard while paused closes that pause at its occurrence. Reads declare calculatedAtUtc without changing stored sequence, revision or server reception metadata.

## Reconciliation outcomes

| Outcome | Client action |
|---|---|
| Exact successful replay | Acknowledge the queued operation; retain newer local state and fetch current details if necessary. |
|409 idempotency_conflict | The same identity's operation UUID was reused for different content. Reconcile explicitly; do not invent a replacement UUID to overwrite history. |
|409 activity_sequence_gap | Fetch owned lastSequenceNumber; send the missing predecessor from the device queue, then retry the rejected operation unchanged. |
|409 activity_sequence_conflict | An unrecognized older position is already occupied. Reconcile against the accepted state; do not silently renumber or overwrite a competing history. |
|409 activity_concurrency_conflict | A preflight-valid operation lost the conditional save race. Read current state and reconcile; the server does not reload and reapply it. |
|429 rate_limit_exceeded | Respect lease-derived Retry-After and resend the same operation/content. Rejection reserves neither an accepted key nor a sequence. |
|503 or lost response | Commit outcome may be unknown. Retry the same UUID/content; its durable accepted receipt determines whether it already committed. |
|404 activity_not_found | The activity is absent or inaccessible. No foreign activity existence or operation result is disclosed. |

Every error body uses the shared Problem Details code/trace contract. Identity400 validation_failed, Athlete revision412/428 and their published endpoints are unchanged.

## Single simultaneous run and pending processing

Only InProgress or Paused occupies the user's active slot. Processing, Completed and Discarded do not block another start. Finishing enters Processing with frozen timing and releases the recording slot; several pending Processing runs may coexist with one active run. SPEC-004 adds no processing worker/job, automatic Completed result, public completion operation or Processing discard escape. Do not show GPS distance/pace/calories or promise a processing completion time. Discard is only allowed before finish and preserves its UUID/receipts permanently in this feature.

## Private history

GET /api/v1/activities/{id} reads one owned run. GET /api/v1/activities accepts limit1–100(default20), one exact status, startedFrom inclusive and startedTo exclusive. All owned states, including Discarded, are included without a status filter. Results order by start descending then database UUID descending. Empty history is items[],nextCursor:null,hasMore:false.

Return the protected nextCursor unchanged with the same owner and filters; page size may change. Raw tokens over4096bytes are400; tampered/foreign/filter-mismatched tokens are422. Shared durable environment-specific keys support continuation across hosts/restarts. Stable data traverses without duplicates/omissions; this is not a snapshot export while data changes. Responses are no-store and do not expose owner IDs/internal Version; Activity deliberately does not reuse Athlete ETags for live duration observations.


## Recording while earlier runs are pending

After an accepted Finish202, send a new activity UUID, new operation UUID and sequence1 for the next run. Old runs remain Processing with their original timing and processingPending=true; starting again does not claim a processing job or complete/discard them. Timelines and sequences are independent per run.

An old Start/Finish exact retry remains the original historical200/202 outcome even while a newer run is active. Do not replace the newer local recording with that old snapshot. A distinct start is blocked only while an InProgress/Paused run exists.

If Finish and Start overlap, the Start may409 when its availability check observed the old active run. After confirming/reconciling Finish, retry the same rejected Start IDs; rejection did not reserve them. If Finish failed503 or lost its response, the commit may already have released the slot: a new Start can201 while an exact old Finish retry recovers its frozen202 outcome. If Finish did not commit, the old run remains active. Always reconcile using owned details/stable operation identities; never invent a new key solely to retry or silently overwrite another device.
