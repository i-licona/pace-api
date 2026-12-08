# Feature Specification: SPEC-004 — Running Activities Management

**Feature Branch**: None created; feature directory `004-running-activities` is independent of a branch.

**Created**: 2026-11-30

**Revised**: 2026-12-03 — active-activity policy revision

**Status**: Revised policy implemented and verified2026-12-03 —316/316 tests; see quickstart.md. Prior archived evidence applies to the previous revision.

**Input**: Revised user-provided SPEC-004, preserved verbatim in [source-request-2026-12-03.md](source-request-2026-12-03.md). The original input remains in [source-request.md](source-request.md); the prior accepted specification is retained in [history](history/2026-11-30/spec.md). Dependencies: SPEC-001, SPEC-002 and SPEC-003. This document defines observable requirements; supplied technical constraints remain in the source documents for planning. The latest active-activity policy supersedes its earlier clarification. See [revision impact](revision-2026-12-03.md) before using prior plans, tasks or test evidence.

## Clarifications

### Session 2026-11-30

- Q: Should SPEC-004 preserve the existing lowercase error convention or introduce uppercase activity-specific codes? → A: Option A. All new codes use lowercase snake_case; shared SPEC-002/003 codes and statuses remain unchanged. Uppercase examples in source-request.md are historical input, not wire aliases.

- Q: Can a user register more than one running activity at a time? → A: The original clarification counted InProgress, Paused and Processing together. **Superseded by the user-provided revision of 2026-12-03 below**; retained only as decision history.

### Revision 2026-12-03

- The new source explicitly defines active as InProgress or Paused only. At most one such activity may exist per athlete. Processing, Completed and Discarded do not block starting another run. This replaces the former Processing-blocking policy.
- Processing remains pending and rejects new lifecycle mutations; it is not automatically completed or discarded when another run starts. Exact previously accepted operations remain replayable.
- The previously confirmed lowercase snake_case/shared-error compatibility decision remains in effect. Uppercase labels in either source document do not introduce aliases or replace existing wire codes.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Start my private run (Priority: P1)

As an authenticated athlete with an active registered identity and an existing profile, I can start a run using an identifier created on my device, including when the start happened offline.

**Why this priority**: Establishes the owned activity on which every subsequent lifecycle operation depends.

**Independent Test**: With an eligible athlete and no active activity (InProgress or Paused), submit a start, retrieve it in an independent session, and retry the same operation.

**Acceptance Scenarios**:

1. **Given** an eligible athlete without an active activity (InProgress or Paused), **When** a valid start with a new activity identifier, operation identifier and initial sequence1 is accepted, **Then** one private InProgress activity is stored with immutable ownership and the original occurrence time; creation is distinguishable from replay.
2. **Given** an accepted start, **When** its identical operation is retried after a lost response, **Then** its accepted outcome is returned without a second activity, version advance or timing change.
3. **Given** an existing InProgress or Paused activity, **When** a different activity is started, **Then** an active-activity conflict is returned and neither activity is replaced or discarded.
4. **Given** no active local identity or no athlete profile, **When** a start is attempted, **Then** established eligibility errors are returned without implicitly registering an identity/profile.
5. **Given** simultaneous starts from different devices for one athlete, **When** both seek different identifiers, **Then** exactly one new activity is accepted and the other receives a conflict.

---

### User Story 2 - Pause and resume without corrupting timing (Priority: P1)

As an athlete, I can record stops and subsequent resumptions so my moving time excludes accepted pause intervals.

**Why this priority**: Correct pause history is essential to meaningful run timing and offline synchronization.

**Independent Test**: Start a run, pause at a known occurrence time and resume later; inspect its state, one closed pause interval and calculated durations.

**Acceptance Scenarios**:

1. **Given** InProgress and the next sequence, **When** a valid pause is accepted, **Then** status becomes Paused with exactly one open interval.
2. **Given** Paused, **When** a valid next resume is accepted, **Then** the open interval closes and status becomes InProgress.
3. **Given** an accepted pause/resume, **When** an exact retry arrives, **Then** no extra interval or lifecycle change is created.
4. **Given** Paused, **When** a new pause operation is submitted, **Then** a state conflict is returned; resuming InProgress is likewise rejected.
5. **Given** an event earlier than the preceding accepted occurrence, **When** it is submitted, **Then** validation fails with no state or timing changes. Equal successive timestamps are permitted and produce zero-length intervals.

---

### User Story 3 - Finish and preserve a run for later processing (Priority: P1)

As an athlete, I can finish a running or paused activity and preserve its final timing while acknowledging that route processing is not yet available.

**Why this priority**: Defines finalization honestly without inventing GPS results or a processing job.

**Independent Test**: Finish both an InProgress run and a separately prepared Paused run with known event times; verify frozen totals and Processing status.

**Acceptance Scenarios**:

1. **Given** InProgress, **When** the next finish is accepted, **Then** finish time is stored, totals are frozen and status becomes Processing.
2. **Given** Paused, **When** finish is accepted, **Then** the open pause closes at the finish occurrence and contributes to paused time.
3. **Given** Processing, **When** details or history are read, **Then** the response continues to identify pending processing, with no fabricated distance, pace, calories or completed-processing claim.
4. **Given** a finalized run, **When** a new pause, resume, finish or discard is submitted, **Then** a finalization/state conflict is returned; an exact retry of its accepted finish still succeeds as replay.
5. **Given** one or more Processing activities and no InProgress or Paused activity, **When** a new valid start is submitted, **Then** it is accepted without completing, discarding, changing the timing of or removing any Processing activity.
6. **Given** Processing history and an already InProgress or Paused activity, **When** another distinct start is submitted, **Then** the active-activity conflict is returned.
7. **Given** Processing history and no active activity, **When** twenty distinct starts compete, **Then** exactly one becomes InProgress and the others conflict; Processing records remain unchanged.
8. **Given** a newer active run, **When** the exact accepted finish of an older Processing run is retried, **Then** its original outcome is replayed and the newer run is unchanged.

---

### User Story 4 - Discard a run safely (Priority: P1)

As an athlete, I can discard an InProgress or Paused run that I do not want to continue, while retaining enough history to prevent duplicate synchronization.

**Why this priority**: Provides a terminal exit for unfinished runs and releases the single active slot.

**Independent Test**: Discard running and paused examples; verify terminal status, stable timing, retry recognition and the ability to start another run.

**Acceptance Scenarios**:

1. **Given** InProgress or Paused, **When** a valid discard is accepted, **Then** status becomes Discarded and ownership/history remain; no physical deletion occurs.
2. **Given** a discarded run, **When** a new resume, pause, finish or discard is requested, **Then** it is rejected without mutation; its identical accepted discard is replayable.
3. **Given** a discarded run and no other active activity, **When** a new run is started, **Then** the previous run does not block it.

---

### User Story 5 - Reconcile offline and competing-device operations (Priority: P1)

As a mobile user, I can synchronize lifecycle events in their original order and distinguish a successful retry from missing history or a conflicting edit.

**Why this priority**: Connectivity interruptions and multiple devices must not silently replace accepted history.

**Independent Test**: Submit a delayed start/pause/resume/finish chain, replay earlier accepted operations after later changes, then submit gaps, stale sequences and conflicting identifiers.

**Acceptance Scenarios**:

1. **Given** a valid offline sequence, **When** its operations reach the service in order, **Then** durations use client occurrence times, with separately recorded reception times.
2. **Given** last accepted sequenceN, **When** a new operation with sequenceN+2 arrives, **Then** a sequence-gap conflict is returned, preserving N; after N+1 succeeds the previously rejected request can be tried again.
3. **Given** accepted sequenceN, **When** an unknown operation claims N or an earlier sequence, **Then** a sequence conflict is returned. An identical previously accepted operation is recognized before sequence/state checks and is replayed.
4. **Given** an accepted operation identifier, **When** that identity reuses it for different activity/action/sequence/time content, **Then** an idempotency conflict is returned without changing either activity.
5. **Given** two new operations competing for the same next sequence, **When** both arrive concurrently, **Then** at most one commits; the other receives a documented conflict rather than overwriting history.
6. **Given** the accepted outcome was committed but its response was lost, **When** retried from another service session, **Then** the outcome remains recoverable. Cleanup must never allow the operation to execute a second time.

---

### User Story 6 - View my activity details and history (Priority: P2)

As an athlete, I can inspect only my own activities and navigate a consistently ordered, bounded history.

**Why this priority**: Makes persisted activity history useful without exposing private records or requiring future GPS processing.

**Independent Test**: Prepare owned activities with tied start times and different states; navigate all pages, filter by status/date and try a second account.

**Acceptance Scenarios**:

1. **Given** an owned activity, **When** read, **Then** its identifier, state, lifecycle timestamps, durations and creation/update times are returned. A running/paused observation identifies the instant used for duration calculations without modifying the activity.
2. **Given** an inaccessible or nonexistent activity identifier, **When** read or mutated through its identifier-based operation, **Then** the same not-found outcome is returned without disclosing another athlete's record.
3. **Given** unchanged matching data, **When** all history pages are traversed, **Then** every owned matching activity appears exactly once in descending start-time and descending identifier order.
4. **Given** valid status/start-date filters, **When** history is requested, **Then** only matching owned items are returned, with a next cursor and a more-results indicator when appropriate.
5. **Given** empty history, **When** listed, **Then** the result is successful with no items, no next cursor and no more results.
6. **Given** a malformed, tampered, foreign-account or filter-mismatched cursor, **When** submitted, **Then** it is rejected without foreign data disclosure.

### Edge Cases

| Case | Required observable result |
| --- | --- |
| Pause before start / operation on absent record | Activity not found; no implicit creation. |
| Resume before pause, new repeated pause/resume | State conflict; exact accepted retries are replays instead. |
| New finish/discard repeated or mutation after finish | Finalized/state conflict; no mutation. |
| Mutation after discard | State conflict; exact accepted retries remain safe. |
| Finish while paused | Close the final pause at finish and freeze coherent totals. |
| Discard while paused | Close its pause at discard and freeze totals; retain discard occurrence separately from finish. |
| Invalid chronology, local time with no offset, invalid/future time beyond tolerance | Validation failure; retain accepted history unchanged. |
| Same-time adjacent events | Accept if sequence/state are valid; zero duration is allowed. |
| Very delayed event or long time gap | Preserve original occurrence; apply the explicit policy below rather than replacing it with reception time. |
| Existing activity identifier | Exact eligible retry replays; a different start conflicting with the identifier fails and never reassigns it. |
| Same operation identifier / changed payload | Same accepted identity/content replays; changed content conflicts. |
| Missing sequence field or nonpositive value | Invalid input; it is distinct from a valid sequence that skips a prior operation. |
| Gap / stale sequence | Distinct reconciliation conflicts; no automatic reorder, replay under another identifier or overwrite. |
| Concurrent same-operation retries | One durable application, recoverable equivalent accepted outcome for each exact retry. |
| Concurrent different starts / lifecycle changes | One permitted winner; other requests conflict with no orphan history or partial timing. |
| Missing profile / inactive identity / expired authentication | Existing eligibility/authentication outcomes; zero activity writes. |
| Cross-account activity or operation result | No access; foreign idempotency data is never used as authorization. |
| Temporary dependency failure / unknown fault | Shared safe failure document and trace reference; no raw internals. |
| Invalid limit, date/status filter or cursor | Predictable validation rejection; no unbounded results. |
| Service restart / lost response | Persisted ownership, sequence, timing and retry recognition remain intact. |
| Processing without future route processing | Remains pending but does not occupy the active slot; another run may start if no InProgress/Paused activity exists; no completion/job is fabricated. |
| Finish/start race | Before finish takes effect, a different start may conflict; after finish takes effect, it may succeed. No outcome may leave two InProgress/Paused activities. A rejected start reserves no identifier and may be retried. |
| Multiple pending Processing activities | Retained independently with frozen timing; none blocks the single active slot or changes another run's replay history. |

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Only authenticated users with an active registered local identity and an existing athlete profile MUST access activity operations. Resolution MUST reuse approved Identity/Athlete contracts, without implicit registration or inspecting another capability's private records.
- **FR-002**: Each activity MUST belong to exactly one current athlete resolved from trusted context. Ownership MUST remain immutable; supplied owner identifiers MUST be rejected.
- **FR-003**: An athlete MUST be able to start a private running activity with a valid nonempty device-generated activity identifier, nonempty operation identifier, UTC-representable occurrence time and initial sequence1. New activity state MUST be InProgress.
- **FR-004**: Activity identifiers MUST be permanently unique and never reassigned, including after discard or cleanup. A conflicting creation MUST fail without returning another athlete's representation.
- **FR-005**: At most one activity in InProgress or Paused per athlete MUST exist. Processing, Completed and Discarded MUST NOT occupy this active slot or prevent a new start. Multiple retained Processing activities MAY coexist with one active activity. The active limit MUST hold across concurrent sessions/devices and service instances, without replacing, completing or discarding any existing activity.
- **FR-006**: The public lifecycle MUST allow only InProgress→Paused (pause), Paused→InProgress (resume), InProgress/Paused→Processing (finish), and InProgress/Paused→Discarded (discard).
- **FR-007**: Completed and Discarded MUST be terminal. Processing→Completed MUST remain reserved for future processing; no public mobile operation or automatically completing worker is introduced here. Processing MUST reject new mobile lifecycle changes but MUST NOT block another activity's start under FR-005.
- **FR-008**: Every accepted change MUST preserve the original start and all accepted pause/resume/finalization/discard occurrences, with distinct server reception metadata sufficient to audit the chronology. Client-reported times MUST NOT be presented as tamper-proof evidence.
- **FR-009**: At most one pause interval MAY be open. Paused MUST have exactly one; InProgress and finalized/terminal states MUST have none. Intervals MUST not overlap or have negative length.
- **FR-010**: Elapsed time MUST equal the interval from start to finish, discard or the declared ongoing observation time. Paused time MUST reflect accepted pause intervals, including an open interval through that observation. Moving time MUST equal elapsed minus paused, with all totals nonnegative and moving no greater than elapsed.
- **FR-011**: Accepted occurrence times MUST be nondecreasing by sequence and use explicit UTC/offset representations normalized to UTC. Server reception time MUST NOT replace a delayed event's occurrence. The future-time/long-gap and whole-second policies in Assumptions MUST be documented and tested.
- **FR-012**: Each state-changing request MUST have a stable operation identifier and positive integer sequence. After creation, a new operation MUST claim precisely the next sequence for that activity.
- **FR-013**: Exact accepted retries MUST return the original accepted outcome, identified as a replay, without reapplying a transition, creating intervals or advancing time/version/sequence. Recognition MUST occur after current eligibility/ownership checks but before new-operation sequence, state and single-active checks.
- **FR-014**: Within an identity, an operation identifier MUST identify one accepted activity/action/sequence/occurrence payload. A reuse with different semantic content MUST return an idempotency conflict. Another account's identifier MUST neither grant access nor reveal the stored result.
- **FR-015**: Valid sequences that skip the next expected value MUST produce sequence-gap conflicts; unrecognized old/used sequences MUST produce sequence conflicts. Missing required sequence input MUST be treated as validation, not silently defaulted. The outcome MUST allow reconciliation using owned current details and last accepted sequence.
- **FR-016**: Activity state, pause intervals, accepted sequence, revision and durable retry outcome MUST commit atomically. Concurrency MUST reject losing incompatible operations without partial changes or a blind overwrite. Exact competing retries MUST converge on the one accepted result.
- **FR-017**: Retry facts MUST remain durable for the retained activity lifetime. The MVP MUST NOT expire accepted operation identifiers, semantic-content identity, sequence or the metadata needed to recover accepted outcomes. Cleanup MUST NOT erase duplicate recognition or free an activity identifier for reuse.
- **FR-018**: Finishing MUST freeze its timing and enter Processing, clearly identifying pending work. The feature MUST NOT return invented GPS-derived metrics, claim Completed or claim a processing job has been scheduled without an actual durable mechanism.
- **FR-019**: Discard MUST be a logical terminal transition, not physical deletion. It MUST preserve enough ownership, timing and operation history to enforce safe retries and permanent identifier uniqueness.
- **FR-020**: Owned details MUST include activity identifier, status, start/finish times, elapsed/moving/paused seconds, creation/update times and the information needed for sequence reconciliation. Ongoing durations MUST declare their calculation instant and reads MUST NOT change stored state or revision.
- **FR-021**: Identifier-based reads and mutations MUST give indistinguishable not-found outcomes for absent and inaccessible activities. No history item, private timing, owner association or replay result MAY cross account boundaries.
- **FR-022**: History MUST use opaque cursor pagination with default20 and maximum100 items, stable descending start time then descending identifier, optional status and start-date-range filters, and Items/NextCursor/HasMore information. Stable matching data MUST traverse without duplicates or omissions.
- **FR-023**: Cursors MUST be validated and bound to the eligible owner and selected filters; malformed, tampered or mismatched cursors MUST fail without disclosing data. Filtering and pagination MUST be bounded and deterministic.
- **FR-024**: Syntax, semantic validation, authentication/eligibility, absent profile/activity, duplicate activity, active-activity, state/finalization, idempotency, gap/stale sequence, concurrent change, temporary dependency and unexpected failures MUST have distinguishable documented outcomes using the existing single error-response and trace-correlation mechanism.
- **FR-025**: All new error codes MUST use lowercase snake_case. Shared SPEC-002/003 codes and statuses MUST remain unchanged; activity-specific failures MUST use the canonical codes below. Uppercase names in either source request MUST NOT become alternate wire codes. Activity semantic validation uses validation_error with422; Identity validation_failed remains400.
- **FR-026**: Private responses MUST avoid unnecessary personal information and use the established private-response protections. Diagnostic output MUST omit tokens, full private payloads, internal queries, credentials and raw unexpected exception details while retaining safe traceability.
- **FR-027**: Mutation limits MUST be documented and configurable so a valid ordered offline chain is not mistaken for duplicate abuse. A rejected limited request MUST remain safely retryable and preserve the existing retry guidance.
- **FR-028**: The supplied seven create/lifecycle/detail/history operations, public input/output fields, success versus replay semantics, error outcomes, timing policy and reconciliation instructions MUST be documented for mobile clients. The latest supplied interface requirements remain binding, together with the explicitly retained error-code compatibility decision; both source requests remain available for planning.
- **FR-029**: Existing identity authentication/registration, athlete profiles, health/system behavior and previously accepted privacy/error contracts MUST remain operational. Existing solution and data MUST be extended rather than recreated or reset.
- **FR-030**: Every lifecycle, boundary, privacy, retry, ordering, cursor and concurrent scenario MUST have meaningful automated coverage; persistence, durable retry recognition, uniqueness and concurrency MUST be verified across independent sessions and service instances.

### Accepted failure-code contract

The accepted option A continues to supersede uppercase examples in both source requests. Existing shared Problem Details shape, type convention, trace correlation and single-response ownership remain unchanged.

| Failure | Status | Canonical errorCode |
| --- | --- | --- |
| Missing or invalid user authentication | 401 | authentication_required |
| Insufficient permission | 403 | access_denied |
| Inactive local identity | 403 | identity_disabled |
| Local identity registration required | 409 | identity_registration_required |
| Athlete profile missing | 404 | athlete_not_found |
| Activity absent or inaccessible | 404 | activity_not_found |
| Existing InProgress or Paused activity | 409 | active_activity_exists |
| Conflicting activity identifier | 409 | activity_identifier_conflict |
| Invalid lifecycle state | 409 | invalid_activity_state |
| New operation after finish (Processing/Completed) | 409 | activity_already_finished |
| Reused operation identifier with different semantic content | 409 | idempotency_conflict |
| Missing predecessor (a valid sequence skips the next value) | 409 | activity_sequence_gap |
| Unrecognized old/used sequence | 409 | activity_sequence_conflict |
| Optimistic concurrency conflict | 409 | activity_concurrency_conflict |
| Semantically invalid input, including missing/nonpositive sequence | 422 | validation_error |
| Malformed request | 400 | invalid_request |
| Unsupported content type | 415 | unsupported_media_type |
| Managed-pipeline oversized request | 413 | payload_too_large |
| Applicable request limit exceeded | 429 | rate_limit_exceeded |
| Known temporary dependency unavailability | 503 | service_unavailable |
| Unexpected/unclassified fault | 500 | internal_error |

A new operation on Discarded uses invalid_activity_state. An exact accepted retry is resolved before new state/sequence checks, subject to current eligibility and ownership. Existing Identity validation_failed400 and Athlete revision-specific errors remain unchanged. Retain WWW-Authenticate, Retry-After and other relevant shared headers. The table specifies outcomes; implementation belongs to later planning/tasks.

### Key Entities *(include if feature involves data)*

- **Running activity**: Device-identified private run with immutable athlete ownership, lifecycle state, original start, optional finish, authoritative durations, creation/update reception times, current revision and last accepted sequence.
- **Pause interval**: A start occurrence and optional end occurrence belonging to one activity; no overlap and at most one open interval.
- **Lifecycle operation**: Identity-scoped stable operation identifier, activity/action, sequence, client occurrence, server reception, semantic request identity and durable accepted outcome; provides replay recognition without authorizing access.
- **Accepted outcome**: The original operation's result and revision/timing observation, recoverable even after later changes; it is not a claim that the activity is still in that old state.
- **Eligible athlete**: Existing active local identity linked to an existing athlete profile through its owning capability's approved contract.
- **History page/cursor**: Bounded owned activity results and an opaque continuation tied to owner, filters and deterministic order; no snapshot guarantee during changing data is implied.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every valid creation acceptance case yields exactly one persisted owned InProgress activity with its original device identifier and occurrence; every ineligible case yields zero activity writes.
- **SC-002**: Every permitted transition succeeds and every prohibited new transition is rejected with zero partial state, timing or history changes.
- **SC-003**: For a run started at12:00, paused at12:15, resumed at12:20 and finished at12:45, elapsed time is2700 seconds, paused300 and moving2400, regardless of later reception times. Finishing while paused includes that final interval.
- **SC-004**: Twenty concurrent distinct starts for one eligible athlete produce exactly one success and one active activity, including when the athlete already has Processing history; all other attempts report conflicts with zero orphan operations or intervals.
- **SC-005**: Twenty concurrent identical retries produce one durable lifecycle change and one recoverable accepted outcome; all eligible exact retries receive equivalent replay results.
- **SC-006**: Replays tested after later transitions and service restart preserve original accepted outcomes, ownership and current state; reusing an accepted operation identifier with changed content always conflicts.
- **SC-007**: All gap, stale-sequence and competing-device acceptance cases preserve contiguous accepted history and allow the athlete to distinguish retry, missing operation and real conflict.
- **SC-008**: Every accepted timing example satisfies elapsed=paused+moving, nonnegative totals, no overlapping intervals and a declared ongoing observation instant; invalid timestamps cause zero changes.
- **SC-009**: Traversing at least105 stable matching activities, including tied start times, returns each exactly once through pages of20; limits over100 and tampered/foreign/mismatched cursors are rejected.
- **SC-010**: Every anonymous, inactive, unregistered, missing-profile and cross-owner acceptance case is denied appropriately; zero foreign private activities, timings or retry results appear in responses or captured diagnostics.
- **SC-011**: Every documented failure category uses the resolved stable code and existing traceable shared error shape exactly once whenever a body is appropriate; prior feature regression cases keep their accepted outcomes.
- **SC-012**: Across every finish-then-start acceptance case, a new activity succeeds when no InProgress/Paused activity exists, even with one or more Processing records. Those records retain frozen totals and retry outcomes, with no fabricated processed metrics or scheduled-work claims. When an active run already exists, every additional distinct start conflicts. Discarded runs cannot be resumed and do not block a new start.
- **SC-013**: After independent sessions/restarts, all accepted activities, pauses, ownership, revisions and retry facts remain recoverable. All required lifecycle, offline, ownership, pagination, concurrency and prior-feature acceptance checks pass before implementation is considered complete.

## Assumptions

- This invocation revises specification artifacts only. It does not change production code, generate a replacement technical plan/tasks, run migrations or certify runtime behavior. The previous implementation and its295-test evidence address the prior policy and cannot certify this revision. Complete supplied technical constraints and seven interface contracts remain in the source documents for replanning.
- Active means InProgress or Paused; Processing is finished recording but awaiting future processing. Finishing releases the active slot without requiring a processor. No Processing→Discarded escape, automatic completion, pending-processing-count limit or cross-run event chronology is inferred. Each run keeps its own ordered events and frozen outcome history.
- Existing eligibility is reused for all operations: missing/invalid authentication is denied; inactive identities and unregistered local identities keep their established outcomes; an eligible identity without an athlete profile receives the existing missing-profile outcome. No new provider scope or auth system is inferred.
- OperationId in the supplied bodies is the canonical retry identity; an additional mandatory independent retry header is not inferred. Scope is the current local identity plus operation identifier; activity, action, sequence and normalized occurrence are part of the semantic content. Equivalent property ordering or equivalent explicit offsets do not create different semantic requests.
- Successful replay returns the original accepted operation result and identifies replay explicitly. A replay of an old start may describe InProgress even when current details are now Paused/Processing; clients reconcile current state with an owned read and MUST NOT treat the historical result as a newer change. Durable accepted facts are retained for the activity lifetime; no expiry of successful deduplication records is introduced. Rejected requests are not accepted lifecycle facts and can be reevaluated after reconciliation.
- Sequence1 establishes creation; each new operation advances by exactly1. Equal occurrence timestamps are allowed; a missing predecessor is not automatically created, queued or reordered. Reconciliation details expose the last accepted sequence; a separate lifecycle-history download endpoint is outside scope.
- Timestamp-policy default: reject occurrence times more than5 minutes beyond server reception; accept older ordered events without imposing an offline-age cutoff. Preserve and flag an accepted inter-event gap over24 hours for safe operational review rather than rejecting or truncating a legitimate delayed run. These are explicit MVP defaults, not fraud guarantees or medical judgments.
- Timestamp inputs carry an explicit UTC/offset and are normalized to UTC; reception time is independently server-recorded. Persist subsecond occurrence information. Present whole elapsed and paused seconds by truncating nonnegative total durations once, and derive moving seconds by subtraction so presented totals remain additive. For ongoing reads, use a declared server observation no earlier than the latest accepted occurrence, including the allowed future-clock tolerance; never let a read create a negative interval.
- Mutation outcomes calculate timing as of their accepted occurrence, keeping initial-start totals zero and replay results stable. Ongoing reads may show later observations without rewriting state. Processing/Completed totals freeze at finish. Discard closes any open pause and freezes at discard occurrence; discard is not misrepresented as finish, and its occurrence remains auditable.
- History without a status filter includes all owned states, including logical Discarded records. A single optional status filter selects an exact supported state. Start-date range uses an inclusive lower bound and exclusive upper bound; a reversed/empty specified range is invalid. Default ordering is StartedAt descending then identifier descending. Page size may change within1–100; cursor owner/filter binding is mandatory. No full snapshot consistency is promised while records/filters change.
- No GPS collection/storage, routes, distance/pace/calories/elevation/heart-rate computation, statistics, social/public sharing, training, live transport, distributed broker/cache or complete processing worker is included. No speculative event publication or future integration service is required merely to name lifecycle facts.
- Significant architecture and persistence decisions belong to the later plan/ADR workflow under the existing constitution. Existing migrations/data and proposed ADR acceptance states remain unchanged.
