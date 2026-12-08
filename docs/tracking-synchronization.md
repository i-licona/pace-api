# GPS tracking and offline synchronization

Tracking stores immutable raw GPS observations independently from Activity lifecycle. An eligible owner may upload to InProgress, Paused or Processing activities while the upload is Receiving. Only Processing admits a new manifest completion. Completion freezes the GPS dataset and final interval; Activity remains Processing. No worker, distance, pace, calories or movement calculation is introduced.

## Private API

All operations reuse the existing signed OIDC user-token validation, active local identity and athlete profile. No new OAuth scope or registration flow is required. Flutter continues to use the configured external provider's Authorization Code flow with S256 PKCE; this backend feature does not implement mobile GPS acquisition or local storage.

| Method | Route under `/api/v1/activities/{activityId}` | Result |
| --- | --- | --- |
| POST | `/track-points/batches` | Durable five-field batch acknowledgement |
| GET | `/track/sync-status` | Unique count, highest sequence, bounded missing ranges and classification reference |
| POST | `/track/complete` | Original four-field completion summary |
| GET | `/track-points?limit=100&cursor=...` | Private acquisition-order point page |

Success and error responses use `Cache-Control: no-store`. Successful mutations return `Idempotency-Replayed: false|true`; the batch body's `alreadyProcessed` agrees with it. GPS operations expose no ETag, internal Version, Location or processing-job promise. Absent and foreign activities both return `activity_not_found` before private progress/receipt disclosure.

## Durable client identities and raw facts

Persist the original activity ID, batch UUID and semantic payload on the client until acknowledgement is known. Batch identity is scoped to its activity. Completion has its own activity-scoped operation UUID; it may have the same UUID value as a batch. Accepted receipts have no TTL in this feature.

Each batch contains1–100 unique positive Int64 acquisition sequences and finite latitude/longitude, observation time, and optional altitude/accuracy/speed/heading. Latitude is within[-90,90], longitude[-180,180]; optional accuracy/speed are nonnegative and heading is within[0,360). Negative altitude and poor finite accuracy are retained. None of the reported metadata certifies valid running motion. PostgreSQL stores `geometry(Point,4326)` with longitude X/latitude Y; no coordinate rounding or axis conversion is performed.

Use explicit offset/Z timestamps representable in microseconds. A seventh fractional digit is accepted only when zero. Sequences determine acquisition order and known timestamps must be nondecreasing across batches and neighbors. New points allow5seconds before known start/after known finish and5minutes ahead of server reception. There is no arbitrary offline-age cutoff. Reception and first-batch provenance are stored separately and never replace observation time.

Exact semantic retries compare all point fields after UTC/signed-zero/null normalization, ignoring array/property ordering and numeric spelling. Changed content under an accepted batch UUID returns `track_batch_conflict`; conflicting content at an existing sequence rejects the whole new batch with `track_point_conflict`. Duplicate sequences within one batch are invalid even when identical.

Q1: a new batch containing2 identical old observations and3 new ones acknowledges5 recognized entries but inserts only3 and increases unique route count by3. An all-identical new batch while Receiving gets its own receipt and reception/version advance, with no raw point change. Exact old replay performs no Tracking DML and advances nothing. Once Completed, a new batch ID is rejected even when all entries equal old data; original accepted batch IDs still replay after current admission/ownership checks.

## Offline recovery and manifest proof

1. Synchronize the Activity lifecycle, including Finish into Processing when applicable. An older Processing run may synchronize while a newer InProgress/Paused run remains active.
2. Submit saved batches in any arrival order. Nonconsecutive/interleaved ranges and missing predecessors are permitted when chronology holds.
3. Read sync status and send only missing subsets. Ranges are sorted inclusive integers; default/hard cap100, with `missingRangesTruncated` indicating more. Refresh after repair. Highest sequence alone does not declare final route length or completion.
4. Send `completionOperationId`, `expectedPointCount=N`, `lastSequenceNumber=N`. Completion requires unique count=N, highest=N and no gaps. Explicit0/0 permits a genuinely empty route.
5. A missing/extra/count mismatch returns `track_incomplete`409 with safe bounded ranges, truncation and actual/expected integer counts; it leaves Receiving and reserves no completion key. Repair or correct the manifest and retry with the same rejected identity. The whole proof is independent of the feedback prefix.
6. Exact accepted completion retries return the original summary/time. Changed content or a new completion identity after closure conflicts.

An untouched owned run reads as Receiving/count0/highest0, null reception/completion time and empty ranges/pages, without creating a database row. This differs from an explicitly completed empty upload.

On transport cancellation or uncertain commitment, resend the original identity/content after reconnection. A committed receipt is recoverable on another host; the server does not blindly reapply a candidate or compensate by deleting accepted data.429 preserves applicable `Retry-After`; retries consume permits and large backlogs may span windows.

## Late final interval and pages

Q2: an observation accepted before Finish was known remains immutable if a later Finish places it outside the final interval. Such observations stay in unique counts and sequence/manifest proof, so classification alone does not prevent completion. Genuinely new observations outside already known bounds still reject.

Status and pages declare `classificationReference` with start, nullable finish, tolerance5 and `isFinal`. Returned points add `PendingFinalInterval`, `WithinFinalInterval` or `OutsideFinalInterval`. Classification is contextual and computed only for returned points. WithinFinalInterval says nothing about accuracy, pause exclusion or valid movement. Completed uploads freeze the reference for stable pages/future processing; no raw quality flag or original acknowledgement is rewritten.

Pages use ascending sequence keysets, default100/max500 and one extra row to establish `hasMore`. Opaque cursors bind IdentityId/AthleteId/activity/position, have no expiry/page-size binding and are capped at4096 UTF8 bytes. Oversize is400; malformed/tampered/foreign-purpose or mismatched protected cursors are422. Current admission and target ownership remain mandatory. Stable data traverses once; Receiving data can gain lower sequences between requests, so restart/reconcile when necessary.

## Transactions, limits and errors

The approved Activities port locks the owned Activity with FOR SHARE in the same READ COMMITTED transaction as Tracking's upload FOR UPDATE and child changes. This prevents terminal-state admission races without Tracking querying foreign persistence or updating Activity. Existing roots are selected first so historical replay executes no DML; absent roots use INSERT ON CONFLICT followed by a fresh lock SELECT. One SaveChanges/commit precedes acknowledgement. Failed contexts/scopes are disposed before fresh owned receipt recovery. Reads use one read-only REPEATABLE READ snapshot for Activity reference, root, gaps and page.

See [environment variables](environment-variables.md) for batch/body/range/lock/rate configuration. Defaults are100 points,262144 actual body bytes (including chunked bodies),100 ranges,5-second write lock timeout,600 mutation and120 read permits per existing60-second issuer+subject window, zero queue. No distributed cluster quota is implied.

Existing centralized `IProblemDetailsService` writes RFC7807-compatible Problem Details with safe traceId/errorCode. Syntax400, media415, body413, semantic422, ownership404 and current identity/auth errors retain existing meanings. New codes are `invalid_gps_coordinates`, `invalid_gps_timestamp`, `invalid_track_batch`422; `track_batch_too_large`413; and `track_batch_conflict`, `track_point_conflict`, `track_upload_already_completed`, `track_incomplete`, `track_concurrency_conflict`409. Known transient dependencies use503; unexpected/corrupt retained contracts use500 without raw exception details. Challenge, Allow and Retry-After semantics remain owned by the appropriate HTTP mechanisms.

## Operations and verification

Reuse existing `Activities:Cursor:*` durable key/certificate settings and application discriminator. Activity cursor purpose remains `Pace.Activities.HistoryCursor.v1`; Tracking uses `Pace.Tracking.PointCursor.v1`. Both share a dedicated API-only provider, without replacing the authentication/global provider. Retain old ring keys and required prior private certificates, including expired prior certificates, for old-token decryption.

Apply the additive AddGpsTracking migration explicitly before enabling new writes; API startup never migrates. Five tables belong only to Tracking, with internal restricted FKs and standard B-tree support, reusing existing PostGIS. Binary rollback retains accepted GPS/receipt history. Destructive Down/deletion is a separate operation; no cleanup worker is introduced. Existing production transport, storage protection, retention and backup requirements remain.

`Pace.Tracking` metrics cover outcomes, confirmed inserted points, completions/incomplete attempts and latency, using bounded operation/outcome labels only. They are operational signals rather than an exactly-once durable accounting ledger; an uncertain commit recovered as replay is counted as a replay. HTTP instrumentation also covers pre-handler authentication/binding/rate failures. Logs and actual exported spans exclude raw GPS, tokens, SQL and raw unexpected exceptions.

See [SPEC005 validation](../specs/005-gps-tracking/quickstart.md), [implementation evidence](../specs/005-gps-tracking/implementation-evidence.md) and [ADR0006](adr/0006-tracking-ingestion-consistency.md) for the automated real-PostGIS/commit/race/cursor/upgrade proofs. ADR0006 remains Proposed pending maintainer acceptance.
