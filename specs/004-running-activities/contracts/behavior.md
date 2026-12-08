# SPEC-004 behavioral and mobile contract

**Revision**: 2026-12-03. This is the target design contract for the policy revision, not evidence of revised runtime behavior. Preserve existing seven operations and wire shapes. source-request-2026-12-03.md is current input; the earlier confirmed lowercase-code policy remains in force. Prior contracts are archived under history/2026-11-30.

## Public surface and successful responses

| Operation | First acceptance | Exact accepted replay |
|---|---|---|
| POST /api/v1/activities | 201, Location /api/v1/activities/{id} | 200, same Location and original snapshot |
| POST /api/v1/activities/{id}/pause | 200 | 200, original snapshot |
| POST /api/v1/activities/{id}/resume | 200 | 200, original snapshot |
| POST /api/v1/activities/{id}/finish | 202 Processing | 202, original Processing snapshot |
| POST /api/v1/activities/{id}/discard | 200 Discarded | 200, original snapshot |
| GET /api/v1/activities/{id} | 200 private current snapshot | Not an operation replay |
| GET /api/v1/activities | 200 owned paginated items | Ordinary query |

All success/error responses use Cache-Control:no-store. Successful mutations include `Idempotency-Replayed:false` or `true`. Finish also has Location pointing to owned activity details for reconciliation; it confirms the accepted Processing state, not a scheduled job or completed processing. No Retry-After estimate of processing completion is invented.

ActivityResponse has exactly: id, status, startedAtUtc, finishedAtUtc (nullable), elapsedTimeSeconds, movingTimeSeconds, totalPausedSeconds, createdAtUtc, updatedAtUtc, lastSequenceNumber, calculatedAtUtc, processingPending. processingPending is true exactly when status=Processing; it is not a worker/job indicator. No IdentityId/AthleteId, stored Version, request tuple, pause collection, GPS metric or raw persistence data is exposed. Date/time output is normalized UTC. Internal EF Version is not an HTTP ETag. No If-Match, conditional-GET304 or activity412/428 contract is added.

Mutation snapshot observation equals accepted occurrence, so initial start durations are0 even for an old offline start. A read can show larger live durations with the same internal Version; it never writes. Processing/Completed observe finish; Discarded observes its retained discard occurrence. Historical replay body/times/lastSequenceNumber remain unchanged even if current details are now different. Clients must not overwrite newer local state with an older receipt; reconcile with GET.

## Body and query validation

- Write content type is application/json only, checked before deserialization; unsupported media415 even if the body is malformed. Truly missing body400 takes precedence. Root-null/nonobject, syntax error, unknown/duplicate property, wrong scalar type or malformed UUID representation400. Unknown owner/id/version properties are rejected; start explicitly allows activityId only as its device-generated identifier.
- Start fields: activityId UUID, startedAtUtc timestamp string, operationId UUID, sequenceNumber integer. Lifecycle fields: operationId, sequenceNumber, occurredAtUtc. Missing required semantic fields/null/empty UUID/nonpositive sequence422; sequence must fit signed64-bit positive range (out-of-range JSON numeric representation400).
- Timestamp string requires explicit Z or ±HH:mm, ISO8601 date/time and at most7fractional digits; malformed string, missing offset or nonzero submicrosecond precision422. `.123456Z` and `.1234560Z` denote the same accepted instant; `.1234561Z` is422, never rounded. Normalize before semantic comparison. Wrong JSON timestamp type remains400.
- New occurrence must be <=reception+5minutes and >=last accepted occurrence. Equality is allowed. Reject violations422 with safe field messages; no offline-age cutoff. Accepted gap>24h is durably flagged without rejection. Exact replay skips time-dependent/new-transition validation, not basic syntax/eligibility/ownership.
- GET history: limit defaults20 and must be1–100; status is an optional exact case-sensitive state; startedFrom is inclusive, startedTo exclusive, both explicit-offset/microsecond-representable. Supplied from>=to422. Duplicate/unknown query parameters and oversized raw cursor (>4096bytes)400; invalid supplied scalar/filter values or invalid protected cursor422. No required GET body or writable owner filter.
- Cursor is opaque, owner/filter-bound and not page-size-bound. Do not edit, construct or reuse it with different filters/accounts. No expiry is promised. Stable-data ordering is start DESC then UUID DESC as ordered by PostgreSQL; changing data may change later pages, not a snapshot export guarantee. All states, including Discarded, are included unless status is selected. Empty result: items[],nextCursor:null,hasMore:false.

## Authorization and failure precedence

1. Existing routing, Bearer trust, activity rate policy and request syntax/media handling. No custom authentication or second writer.
2. Handler resolves active local Identity then existing Athlete. Missing/invalid token401 authentication_required; inactive403 identity_disabled; unregistered409 identity_registration_required; absent profile404 athlete_not_found. Activities do not require the scopes protecting Identity endpoints.
3. For identifier-based routes, owner-scoped activity lookup. Absent/foreign404 activity_not_found before consulting an operation receipt or exposing its sequence/state. Thus reusing a valid owned operation ID against a foreign/absent route does not reveal the receipt.
4. Structural semantic validation sufficient for the typed request tuple. Next, lookup `(currentIdentity,operationId)` for a successful accepted operation. Tuple match → replay; changed tuple →409 idempotency_conflict. A same-account key used against another owned activity conflicts; the same key string in another identity's independent scope neither authorizes nor exposes a result.
5. For a new operation: future-time validation422, then sequence. Start must be1 (otherwise422). Lifecycle sequence>next →409 activity_sequence_gap, <=last →409 activity_sequence_conflict. New Processing/Completed transition →409 activity_already_finished; Discarded/other disallowed transition →409 invalid_activity_state. Domain then validates chronological occurrence before constructing a change (422).
6. For a different start without an accepted receipt: existing requested UUID →409 activity_identifier_conflict (generic, no owner data), otherwise occupied active slot (InProgress/Paused only) →409 active_activity_exists. A creation body is not a private foreign-activity details endpoint. Do not return the existing record.
7. Conditional transactional save and classified race recovery. Exact concurrent accepted outcome wins over guessed conflict classification. Fresh lookup after disposal never reruns a transition.

Failures that overlap at the same step use the documented order, with tests for compound cases. Field error messages contain rule descriptions, not attempted timestamp/private values. Previously accepted replay remains subject to current user eligibility.

## Canonical retry identity and durable outcomes

OperationId in the JSON body is canonical; an Idempotency-Key header is neither required nor used to override it. Within `(identityId,operationId)`, compare the exact version1 tuple `(activityId,action,sequenceNumber,UTC occurrence)`. UUID spelling, offset spelling, JSON order and trace/reception metadata do not change semantic identity. Duplicate/unknown fields cannot hide extra content because they are rejected before comparison.

Accepted snapshot, action/receipt kind and internal version_after are saved in the same transaction as activity/interval changes. API derives response status from kind+IsReplay, not an HTTP status persisted in Application. Equivalent accepted replay is semantic equality of this public snapshot, not a byte-for-byte promise about HTTP header ordering or JSON whitespace.

No accepted-operation cleanup/TTL exists. Logical discard retains its UUID and accepted operations. Rejected attempts reserve neither a sequence nor a committed operation key and can be resubmitted after fixing/reconciling the cause. If future physical deletion is introduced, permanent UUID/deduplication rules require a separate tombstone design; this feature does not delete them.

## Save-time conflict and unavailable dependency contract

| Condition after failed save and disposed context | Outcome |
|---|---|
| Scoped accepted tuple found, equal | Successful replay of stored outcome |
| Scoped accepted key found, different tuple | 409 idempotency_conflict |
| New start requested UUID already exists / named activity PK violation | 409 activity_identifier_conflict |
| Named active slot violation | 409 active_activity_exists |
| New lifecycle operation passed preflight but lost original-Version, named activity-sequence or named open/opened-sequence pause-index save race | 409 activity_concurrency_conflict |
| Other unique/check constraint, impossible missing accepted key evidence or code defect | 500 internal_error |
| Recognized temporary Npgsql/known EF wrapper failure, including uncertain commit acknowledgment | 503 service_unavailable if response possible |

Unknown outcomes never produce an automatic candidate replay, compensating deletion or claim of rollback. Client retains the same operationId/payload and retries; a committed receipt determines the result. Cancellation/started response behavior remains the shared framework handling, not a second body.

## Error contract and headers

Use existing RFC9457/RFC7807-compatible Problem Details: type urn:pace:problem:<errorCode>, title, status, detail, query-free instance, traceId/errorCode and safe grouped errors/validationErrors for semantic fields. Shared writer only; retain WWW-Authenticate, Allow and lease-derived Retry-After. No Activity failure includes a success snapshot or a new revision. New activity-specific codes and existing shared mappings are those in spec.md. Identity validation_failed400, Athlete validation_error422 and Athlete revision412/428 remain untouched.

Activity mutation limiter default600/minute and reads120/minute, positive configurable policies using existing window/issuer+subject partitions and zero queue. Exact retries consume permits. A429 does not accept/reserve the operation; respect Retry-After and resend the same identity/content. Multiple API instances have per-instance limit capacity; the database invariant remains global.

## Mobile offline example

Start sequence1 at12:00; Pause2 at12:15; Resume3 at12:20; Finish4 at12:45. Send in order when connected using stable device activity/operation UUIDs. Accepted finish is202 Processing with elapsed2700,paused300,moving2400; no GPS metrics. Losing a response means resending the identical operation, not inventing a new operation UUID. A gap means fetch owned details/lastSequenceNumber and send the missing local predecessor; a stale unknown sequence or incompatible concurrent operation requires explicit client reconciliation, never silent overwrite.

Only InProgress/Paused occupy the single active slot. After Finish commits, a second run may start even though the first remains Processing and no processor exists in SPEC-004. The client must not claim pending runs are processed or promise a completion time. Discard remains permitted only before finish and also releases the slot after its transaction commits.


## Active-slot revision and cross-run isolation

The authoritative active predicate is InProgress or Paused. Processing/Completed/Discarded do not block POST /api/v1/activities; multiple Processing records can coexist with one active run. Finishing is202 Processing, closes its pause if any and freezes its timing. It releases the recording slot without scheduling/claiming a job or changing any other activity. A new operation on Processing still returns activity_already_finished409 after the existing sequence/state ordering; exact accepted retries replay their stored result.

With no active run, a new start returns201 even when Processing history exists. With any InProgress/Paused run, another distinct start returns active_activity_exists409. Identical accepted start replay remains200 before current active-slot checks. Old accepted Finish replay remains202 after a newer run starts; it cannot pause, overwrite or release that newer run. Outcome contract version1 and cursor purpose/version1 stay unchanged.

When Finish and a distinct Start overlap, a start that observes the old active run may409. Once Finish is committed, a fresh eligible start may201. Never accept two active rows; rejected attempts reserve no UUID/sequence/receipt and can be retried. If Finish commits but its response fails503/aborts, a different run may still start; the original stable operationId recovers the historical finish outcome. If Finish did not commit, the old run stays active. No hidden retry or compensating completion/delete.

Owner filtering and per-run event ordering remain strict. No comparison between an older run's finish and a different run's start is introduced. History can return multiple Processing rows plus the current active run; page order/status/date/cursor guarantees are unchanged. Mobile clients may record their next run while older runs show processingPending, without promising processing completion time.
