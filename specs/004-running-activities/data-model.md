# SPEC-004 domain and persistence model

**Revision**: 2026-12-03. Retain the implemented model below. Add only AllowMultipleProcessingActivities after20261201045341_AddRunningActivities, using existing PaceDbContext/factory. No new table/column or data rewrite. Activities accesses only its own sets; trusted Identity/Athlete IDs arrive through the public application resolver. Preserve all four historical migrations, foreign schemas and PostGIS.

**Active definition**: InProgress or Paused only. Processing may coexist with other Processing rows and one active row; it remains frozen and rejects new lifecycle mutations. No cross-run chronology restriction.

## Domain objects and transitions

RunningActivity is a concrete aggregate with immutable Id/AthleteId/StartedAtUtc/CreatedAtUtc, private setters and explicit Start/Pause/Resume/Finish/Discard behavior. ActivityStatus has exactly InProgress, Paused, Processing, Completed, Discarded. Processing→Completed is reserved for the future processor; no handler, public route, fake worker or unused MarkProcessed implementation is required now.

| Current | New operation | Result |
|---|---|---|
| Absent | Start, sequence1 | InProgress |
| InProgress | Pause | Paused; open interval |
| Paused | Resume | InProgress; close interval |
| InProgress/Paused | Finish | Processing; close pause if any and freeze at finish |
| InProgress/Paused | Discard | Discarded; close pause if any and freeze at discard |
| Processing/Completed | Any new mobile lifecycle operation | activity_already_finished |
| Discarded | Any new mobile lifecycle operation | invalid_activity_state |
| Other prohibited state/action | New operation | invalid_activity_state |

An exact accepted retry is resolved before the table and does not run another domain operation. Sequence mismatches are evaluated before a new operation's transition. No user-supplied owner or client-supplied server Version is accepted.

## activities.running_activities

| Property / column | PostgreSQL | Rules |
|---|---|---|
| Id / id | uuid | Named PK `pk_running_activities`; client UUID, nonempty, globally unique forever |
| AthleteId / athlete_id | uuid | Nonempty, immutable, trusted resolver value; no foreign entity navigation |
| Status / status | varchar(10) | Exactly the five canonical names |
| StartedAtUtc / started_at_utc | timestamptz | Required UTC microsecond instant, immutable |
| FinishedAtUtc / finished_at_utc | timestamptz nullable | Present exactly for Processing/Completed; >=start |
| DiscardedAtUtc / discarded_at_utc | timestamptz nullable | Present exactly for Discarded; >=start; not mislabeled as finish |
| LastOccurredAtUtc / last_occurred_at_utc | timestamptz | Last accepted occurrence, >=start |
| LastSequenceNumber / last_sequence_number | bigint | >=1; new accepted operation increments exactly1 |
| Version / version | uuid | Nonempty random application-managed token, IsConcurrencyToken/ValueGeneratedNever |
| ElapsedTimeSeconds / elapsed_time_seconds | bigint | Snapshot at last accepted occurrence, >=0 |
| MovingTimeSeconds / moving_time_seconds | bigint | >=0; elapsed=paused+moving |
| TotalPausedSeconds / total_paused_seconds | bigint | >=0, <=elapsed |
| ClosedPausedMicroseconds / closed_paused_microseconds | bigint | Exact accumulated completed pause lengths before flooring; >=0 |
| OpenPauseId / open_pause_id | uuid nullable | Required iff Paused; paired with open start, nonempty when present |
| OpenPauseStartedAtUtc / open_pause_started_at_utc | timestamptz nullable | Required iff Paused; >=start and <=last occurrence |
| CreatedAtUtc / created_at_utc | timestamptz | First server reception, immutable |
| UpdatedAtUtc / updated_at_utc | timestamptz | Latest new accepted server reception, never changed by read/replay |

Reception wall clocks can move backwards across hosts. Do not use `updated_at_utc>=created_at_utc` or reception ordering to reject a valid occurrence chain; ordering is defined by sequence/occurrence. Preserve actual server reception rather than inventing a monotonic clock. The version/sequence still advances once per new accepted change.

Indexes:

- `ux_running_activities_nonterminal_athlete`: UNIQUE(athlete_id) WHERE status IN ('InProgress','Paused'). This is the final multi-host active invariant. The physical name is retained as a legacy identifier for existing exact constraint recovery; it no longer implies that Processing occupies the slot.
- `ix_running_activities_history`: (athlete_id, started_at_utc DESC, id DESC).
- `ix_running_activities_status_history`: (athlete_id, status, started_at_utc DESC, id DESC), supporting the required status-filtered keyset query; verify actual plan before retaining redundant alternatives.

Named checks: `ck_running_activities_ids`, `ck_running_activities_status`, `ck_running_activities_sequence`, `ck_running_activities_occurrences`, `ck_running_activities_terminal_times`, `ck_running_activities_open_pause`, `ck_running_activities_durations`. Do not add generated/default versions, implicit retries or a database timer that rewrites live durations.

## activities.pause_intervals

| Column | Type | Rules |
|---|---|---|
| id | uuid | Nonempty server-generated PK `pk_activity_pause_intervals` |
| activity_id | uuid | Required Activities-owned restricted FK to running_activities(id) |
| started_at_utc | timestamptz | Accepted pause occurrence |
| ended_at_utc | timestamptz nullable | >=start; null only while open |
| opened_sequence_number | bigint | Accepted Pause sequence, >1 |
| closed_sequence_number | bigint nullable | >opened sequence when present |
| closed_by | varchar(7) nullable | Resume/Finish/Discard iff closed |

`ux_activity_pause_intervals_open`: UNIQUE(activity_id) WHERE ended_at_utc IS NULL. `ux_activity_pause_intervals_opened_sequence`: UNIQUE(activity_id, opened_sequence_number). Named checks enforce nonempty IDs, interval order and paired close metadata. The root references its open interval by scalar ID/start to avoid loading closed history; no cyclic root→interval FK is required. Save root and interval effects atomically. Root-open/child-open agreement and no overlaps are Domain + conditional transaction invariants tested through actual writes; SQL CHECK alone does not assert cross-row aggregate facts.

Mutation lookup loads one root row only. Its persisted open-pause ID/start plus last sequence (the Pause sequence while Paused) provide the complete current open interval value. Produce a close effect by that trusted interval ID without a second child read; no inconsistent root/child snapshot can be assembled across READ COMMITTED queries. A single-statement joined snapshot is an acceptable equivalent if needed by EF mapping, but separate root-then-child reads are forbidden. Attach/modify only the interval close fields when saving; never overwrite interval identity/start/open sequence. Root Version still arbitrates concurrent lifecycle changes, rolling back interval effects with a losing root save. Closed interval insertion/closure is bounded; no full-history Include. Both named pause unique indexes are in the save-race recovery allowlist, after scoped receipt lookup.

## activities.lifecycle_operations

Only successfully committed operations exist here. No pending lease rows or accepted-failure cache is introduced.

| Column | Type | Rules |
|---|---|---|
| identity_id | uuid | Trusted local identity; first part of PK scope, not an authentication token |
| operation_id | uuid | Client UUID, nonempty; second part of `pk_activity_lifecycle_operations` |
| activity_id | uuid | Required Activities-owned restricted FK to running_activities(id) |
| sequence_number | bigint | >=1; unique `ux_activity_lifecycle_operations_sequence` with activity_id |
| operation_type | varchar(7) | Start/Pause/Resume/Finish/Discard |
| occurred_at_utc | timestamptz | Exact accepted normalized microsecond instant |
| received_at_utc | timestamptz | First accepted reception, never overwritten by replay |
| semantic_contract_version | smallint | 1; controls typed tuple comparison |
| long_gap_detected | boolean | True for accepted inter-event gap>24h; safe audit flag |
| outcome_contract_version | smallint | 1; retained decoder for durable replay snapshots |
| outcome_kind | varchar(7) | Same canonical accepted action; API maps to success status |
| outcome_snapshot | jsonb | Explicit typed Application DTO snapshot, no internal owner, raw request, SQL or exception |
| version_after | uuid | Root Version produced by this accepted operation, nonempty; internal only |

Named checks: `ck_activity_operations_ids`, `ck_activity_operations_sequence`, `ck_activity_operations_kind`, `ck_activity_operations_contracts`, `ck_activity_operations_snapshot`. Snapshot must be an object; complete semantic validity is enforced by the typed application outcome, not guessed from database JSON. Infrastructure alone serializes/deserializes the versioned snapshot; Application/Domain reference no JSON types. Keep original snapshot decoder until a controlled migration can preserve old outcomes.

Request identity is `(semanticVersion,activityId,operationType,sequenceNumber,occurredAtUtc)` within `(identityId,operationId)`. Compare every tuple component; no cryptographic hash is necessary. Equivalent offsets normalize to one instant. Reception, trace ID, property order and page state are not part of the request. Exact retry after later transitions retains the original snapshot/received_at/version_after and cannot reserve a second sequence.

### Retention

No physical activity deletion or accepted-journal expiry in SPEC-004. Accepted operation identity/sequence/tuple/outcome and permanent activity IDs remain durable, including discarded runs. Rejected requests create no accepted fact and can be retried after missing predecessors resolve. No maintenance endpoint/cleanup worker is inferred. Future deletion/retention changes must preserve identifier tombstones/deduplication and require their own specification/review.

## Time arithmetic and precision

- DateTimeOffset normalized to UTC; accepted client UtcTicks divisible by10. Reject finer instants422 without rounding; `.1234560Z` is equivalent to `.123456Z`. Preserve all accepted fractions. Server clock readings are truncated to microseconds.
- New occurrences must be >=last accepted occurrence and <=reception+5minutes. No age cutoff. Flag accepted gaps>24hours without rejecting them; no fraud-proof claim.
- Sum exact closed-pause microseconds; when Paused add the current open interval through the observation instant. Do not floor each interval separately.
- elapsed=floor((observation-start)/1second), paused=floor(sumPauseLengths/1second), moving=elapsed-paused. Use integer ticks/microseconds, no floating-point TotalSeconds.
- Mutation observation is its occurrence; start totals are0. Active/paused read observation is max(serverNow,lastOccurred). Frozen states observe finish/discard. Every public representation includes calculatedAtUtc.

## Application ports and outcomes

- Athletes `CurrentAthleteIdentity(IdentityId,AthleteId)` and `ICurrentAthleteResolver` provide trusted eligibility only.
- Activities `IActivityRepository` provides detached owner lookup/root+open pause, start UUID collision and HasActiveAsync preflight (InProgress/Paused only), accepted-operation lookup scoped to identity, and `SaveNewAsync`/`SaveMutationAsync` taking candidate+receipt/change set and original Version. No general CRUD/IQueryable/context/HTTP type.
- `IActivityHistoryReader` returns bounded owner-filtered snapshots using plain filter/position records; an optimized query avoids journal/closed-pause loading.
- `IActivityHistoryCursorCodec` returns Result<plain position> and produces opaque strings with owner/filter context; adapter belongs to Api, not Domain/Application serialization.
- `ActivitySnapshot` has12 public fields defined in contracts; `AcceptedActivityOutcome` combines typed action/snapshot and IsReplay. It contains no HTTP status; Api chooses201/200/202.
- ErrorKind existing Conflict/NotFound/Validation/Unavailable suffice. No Activities 412/428 categories or client If-Match requirement.

```mermaid
erDiagram
    RUNNING_ACTIVITY ||--o{ PAUSE_INTERVAL : owns
    RUNNING_ACTIVITY ||--|{ LIFECYCLE_OPERATION : accepts
    RUNNING_ACTIVITY {
        uuid id PK
        uuid athlete_id
        string status
        bigint last_sequence_number
        uuid version
    }
    PAUSE_INTERVAL {
        uuid id PK
        uuid activity_id FK
        datetime started_at_utc
        datetime ended_at_utc
    }
    LIFECYCLE_OPERATION {
        uuid identity_id PK
        uuid operation_id PK
        uuid activity_id FK
        bigint sequence_number UK
        datetime occurred_at_utc
        datetime received_at_utc
        json outcome_snapshot
    }
```


## Revision migration and compatibility

- Implemented migration:20261203205842_AllowMultipleProcessingActivities (logical name AllowMultipleProcessingActivities). Generate its actual timestamp with EF tooling during implementation, after the existing Activity migration. Preserve its predecessor and other historical designer/model files; update only the current model snapshot plus new generated files.
- Up: transactional replacement of ux_running_activities_nonterminal_athlete with the same column/unique setting and the two-state filter above. No receipts, timestamps, IDs, counters, versions, states, pause intervals or contract versions are rewritten.
- Down: old filter includes Processing again. Under drained writes, precheck groups under that old predicate; where count>1 exists, refuse reversal without changing data. A failing stricter-index build must roll back the complete migration transaction, keeping revised index/migration history. Compatible disposable fixtures may reverse and reapply. Prefer roll-forward in operational recovery.
- Current EF model must exactly match the new predicate, including spacing/string expected by metadata tests. Review generated SQL and pending model changes. No startup migration; deploy schema and revised hosts under controlled write drain.
- Retain all existing PK/FK/check/operation/sequence/pause/history indexes. Changing active predicate does not weaken per-run version, chronology, terminal-state or receipt invariants. Direct SQL tests must allow multiple Processing plus one active and reject a second InProgress/Paused.
