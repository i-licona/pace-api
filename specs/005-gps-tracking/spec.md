# Feature Specification: SPEC-005 — GPS Tracking & Offline Synchronization

**Feature Branch**: None created; feature directory `005-gps-tracking` is independent of a Git branch.
**Created**: 2026-12-03
**Status**: Ready for planning — Q1/Q2 resolved; specification quality validated
**Input**: User-provided SPEC-005, preserved verbatim in [source-request.md](source-request.md). Dependencies: SPEC-001, SPEC-002, SPEC-003 and revised SPEC-004. This specification describes observable behavior; technical constraints and the four supplied interface contracts remain in the source for planning. Existing lowercase error-code compatibility is retained.

## Clarifications

### Session 2026-12-03

- Q1: If a new batch contains identical points already stored, what should happen? → A: Option A. Accept identical existing points without reinsertion and store valid new points atomically. acceptedPointCount covers all recognized unique sequence entries in the accepted batch; receivedPointCount remains the unique stored observation count. Conflicting content still rejects the entire new batch.

- Q2: If already accepted points fall outside the final activity interval, should they prevent completing the upload? → A: Option A. Preserve the immutable observations, explicitly classify them as outside the final interval and allow completion when the full manifest is verified. Do not count those samples as valid moving-time/performance evidence or change Activity lifecycle rules.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Upload my recorded GPS observations (Priority: P1)

As an eligible authenticated athlete, I can send a bounded batch of GPS observations for my own run and receive confirmation only when every accepted observation is durably saved.

**Why this priority**: Reliable, private capture is the foundation for every later synchronization and route-processing capability.
**Independent Test**: Prepare an owned eligible run, submit a valid batch, read its points in an independent session and submit a batch containing one invalid observation.

**Acceptance Scenarios**:

1. **Given** an owned InProgress, Paused or Processing run with a Receiving upload, **When** a valid batch of1–100 points is submitted, **Then** its accepted observations and acknowledgement become durable together; no partial success is acknowledged.
2. **Given** an invalid coordinate, timestamp, metadata item or duplicate sequence inside a batch, **When** submitted, **Then** the whole new batch is rejected with no new points, accepted batch key or progress advance.
3. **Given** finite but poor horizontal accuracy, **When** other rules hold, **Then** the raw sample and its reported accuracy are preserved without claiming reliable movement or automatically discarding it.
4. **Given** a run is paused, **When** valid samples are uploaded, **Then** samples may be retained but do not change lifecycle moving/paused/elapsed time.
5. **Given** an owned Completed or Discarded activity, **When** a genuinely new batch is submitted, **Then** eligibility conflict is returned without new observations. A concurrent terminal transition cannot be ignored using a stale precheck.
6. **Given** an older Processing run and a different active run, **When** the older run's GPS batches arrive, **Then** they remain associated only with the requested run; neither run's lifecycle is changed.

---

### User Story 2 - Resume synchronization after connectivity returns (Priority: P1)

As an athlete, I can upload saved observations late and in any batch arrival order, discover missing sequences and resend only the missing subset.

**Why this priority**: A finished offline run must be recoverable without uninterrupted connectivity or resending the whole route.
**Independent Test**: Send sequences7–9 before1–3, query progress, then upload4–6 and verify recovery after a new server session.

**Acceptance Scenarios**:

1. **Given** a Receiving upload, **When** batches arrive in order3,1,2, **Then** valid points are retained by acquisition sequence rather than request arrival.
2. **Given** received sequences1,2,3,7,8,9, **When** status is queried, **Then** count6/highest9 and missing range4–6 are returned; the final route length remains unknown.
3. **Given** only sequences7–9, **When** status is queried, **Then** missing range1–6 is included; acquisition numbering always starts at1.
4. **Given** missing observations, **When** they are sent in bounded valid batches, **Then** gaps close without requiring already acknowledged route data to be resubmitted.
5. **Given** an owned activity with no accepted tracking writes, **When** status or points are read, **Then** status is Receiving with count0/highest0, empty gaps, null reception/completion times and empty points; reads create no upload or activity changes.
6. **Given** more missing ranges than the response permits, **When** status or incomplete-completion information is returned, **Then** only a bounded ordered prefix is exposed with an explicit truncation indicator. Filling those gaps and refreshing exposes subsequent gaps.
7. **Given** a restart after acknowledged persistence, **When** the owner reconnects, **Then** observations, batch recognition and progress remain recoverable.

---

### User Story 3 - Retry safely without duplicate or conflicting GPS data (Priority: P1)

As an athlete, I can resend a batch after losing its response and distinguish an accepted retry from a conflicting edit.

**Why this priority**: Mobile retries and concurrent devices must never silently lose, duplicate or overwrite acknowledged observations.
**Independent Test**: Repeat an accepted batch across two sessions, then reuse its identifier with changed point content and submit competing batches for the same sequence.

**Acceptance Scenarios**:

1. **Given** an accepted activity-scoped batch identity, **When** the same semantic point content is retried, **Then** the original batch identity/count are returned as replay without inserting points or advancing reception/progress again.
2. **Given** a previously accepted batch, **When** its identifier is reused with changed sequence, coordinate, timestamp or metadata content, **Then** a batch conflict is returned without changes.
3. **Given** an existing sequence with different point content, **When** another batch contains it, **Then** the entire new batch conflicts; previously accepted observations are immutable.
4. **Given** multiple identical concurrent submissions, **When** they finish, **Then** there is one accepted durable batch effect and all eligible identical retries converge on its acknowledgement.
5. **Given** the write committed but its response was lost, **When** the original identity/content is retried after restart, **Then** its accepted result is recovered. A pre-commit failure instead leaves no partial accepted facts; the server does not silently reapply a conflicting operation.
6. **Given** an accepted batch and a subsequently completed upload, **When** that accepted batch is retried exactly, **Then** its historical acknowledgement remains recoverable without adding points; a new batch identifier is subject to the closed-upload rule.
7. **Given** a new batch identity containing identical existing observations and valid new observations, **When** accepted, **Then** existing points are not reinserted/edited, new points are stored atomically, acceptedPointCount equals all unique sequence entries recognized in that batch, and receivedPointCount grows only by newly stored observations. A batch containing only identical existing observations can be accepted without increasing the unique point count.

---

### User Story 4 - Verify and finalize the entire route upload (Priority: P1)

As an athlete, I can explicitly declare the final observation count and confirm that the complete route is safely available for future processing.

**Why this priority**: Receiving the highest sequence does not prove that the whole route arrived; a verified immutable dataset is needed before future processing.
**Independent Test**: Finish an owned activity, upload a route with a gap, attempt completion, fill the gap, then complete and retry the same manifest.

**Acceptance Scenarios**:

1. **Given** an owned Processing activity and a Receiving upload, **When** a valid manifest declares countN/lastN and all sequences1–N exist exactly once, **Then** upload status becomes Completed with verified count and stable completion time.
2. **Given** missing points or a mismatch with stored count/range, **When** completion is requested, **Then** recoverable conflict and bounded missing information are returned; the upload remains Receiving and the rejected operation key is not accepted/reserved.
3. **Given** an eligible Processing run with no GPS observations, **When** count0/last0 is explicitly declared, **Then** upload completion succeeds with zero points and no fabricated route.
4. **Given** an accepted completion identity/manifest, **When** retried, **Then** its original summary is returned without new completion time or effects. Reusing that identity with changed content conflicts.
5. **Given** a Completed track upload, **When** a genuinely new batch or different completion manifest is submitted, **Then** conflict is returned with zero inserted points. RunningActivity remains Processing; Tracking does not complete activity processing or claim a scheduled job.
6. **Given** batch ingestion and completion overlap, **When** either succeeds, **Then** Completed always describes the exact verified immutable point set; no subsequently inserted or unverified point can slip into it.
7. **Given** InProgress, Paused, Discarded or Completed activity status, **When** a new upload completion is attempted, **Then** state conflict is returned; only Processing admits new completion.
8. **Given** points were accepted before the final lifecycle interval was known and later Finish places them outside it beyond tolerance, **When** a complete manifest is verified, **Then** the raw observations remain intact, the affected sequences are explicitly classified as outside the final interval and upload completion succeeds. They remain in the verified stored-point count; they do not become valid movement evidence or imply activity processing completion.

---

### User Story 5 - Keep my exact location private (Priority: P1)

As an athlete, I can synchronize and inspect my route without disclosing precise location to other accounts or operational diagnostics.

**Why this priority**: GPS observations are sensitive personal data; ownership and privacy must apply before every acknowledgement, status, completion and page, including retries.
**Independent Test**: Use two accounts against every tracking operation and capture diagnostic output using private coordinate/token sentinels.

**Acceptance Scenarios**:

1. **Given** an absent or foreign activity, **When** any tracking operation is requested, **Then** an indistinguishable not-found result is returned without revealing coordinates, progress, receipt, owner or completion details.
2. **Given** missing/invalid authentication, inactive identity, unregistered identity or absent profile, **When** tracking is requested, **Then** the established eligibility error is returned without implicit registration or tracking writes.
3. **Given** request-supplied ownership fields, **When** submitted, **Then** they are rejected; ownership is derived from the trusted current athlete and requested activity.
4. **Given** valid and invalid GPS uploads or a dependency failure, **When** logs/traces/metrics and error responses are inspected, **Then** no raw coordinates, route arrays, tokens, credentials, internal queries or raw exception details are present; safe trace references and aggregate progress/error counts remain available.
5. **Given** other owned or foreign runs, **When** their identifiers or cursors are substituted, **Then** neither replay identity nor pagination can authorize access to another route. No public route sharing is introduced.

---

### User Story 6 - Retrieve my route in acquisition order (Priority: P2)

As an athlete, I can retrieve my saved observations in bounded pages to reconstruct my route without downloading it all at once.

**Why this priority**: Makes retained route data usable while preserving privacy and supporting long routes.
**Independent Test**: Prepare more than1000 ordered points, including out-of-order batch arrivals, and traverse owner-authorized pages across two sessions.

**Acceptance Scenarios**:

1. **Given** stable owned point data, **When** all pages are traversed, **Then** every point appears exactly once in ascending acquisition sequence with its original coordinates, metadata and observation time; arrival order does not reorder the route.
2. **Given** no page size, **When** points are read, **Then** at most100 are returned. Valid sizes1–500 are supported; larger/invalid sizes are rejected without unbounded data loading.
3. **Given** empty point data, **When** read, **Then** a successful empty items list, null next cursor and false more-results indicator are returned.
4. **Given** a malformed/tampered/wrong-owner/wrong-activity cursor, **When** used, **Then** it fails safely without private data disclosure. A valid cursor continues across service restart and may use a different valid page size.
5. **Given** a Receiving upload changing between pages, **When** late lower sequences arrive, **Then** the client can restart traversal/reconcile; no whole-route snapshot is promised. Completed point data is immutable and supports stable complete traversal.
6. **Given** geographic observations, **When** read back, **Then** latitude and longitude retain their original meaning/precision and are not swapped. No distance, pace, calories or route analytics are returned.

### Edge Cases

| Case | Required observable outcome |
| --- | --- |
| Empty batch | Whole batch validation rejection; no receipt/points/progress. |
| Batch exceeds configured point maximum / body limit | Size rejection; zero new accepted facts. |
| Invalid latitude/longitude/nonfinite values | Reject entire batch; no silent correction/rounding or axis swap. |
| Null optional metadata / poor accuracy | Null permitted; finite nonnegative accuracy retained even if poor, without accuracy guarantee. |
| Negative speed/accuracy, nonfinite altitude, heading outside [0,360) | Reject entire batch. |
| Missing/nonpositive/noninteger sequence or duplicate sequence inside batch | Reject entire batch; no inferred/default sequence. |
| Same batch identity/equal versus changed semantic content | Historical replay versus batch conflict. |
| Same existing point sequence/different content | Whole new-batch conflict; never overwrite. |
| Same existing point sequence/identical content under a new batch | Accept without reinsertion; batch count includes all recognized entries, stored route count only unique observations. Any conflicting entry rejects the complete new batch. |
| Later sequence arrives first / interleaved batch ranges | Accept valid out-of-order data; expose gaps without assuming final length. |
| Timestamp contradiction across known neighboring sequences | Reject incoming contradictory batch, never reorder or rewrite an accepted point. |
| Timestamp before start/after known finish beyond tolerance | Reject genuinely new observations atomically. Preserve/classify previously accepted observations contradicted by later Finish, include them in manifest verification and allow otherwise valid completion. |
| Point recorded while paused | May be stored; does not change lifecycle timing or prove motion. |
| Old Processing run while newer run is active | Upload to the explicitly owned old activity; no active-slot or lifecycle change. |
| Completion without upload record / explicit empty manifest | Logical empty Receiving status; eligible count0/last0 completes without fabricated points. |
| Missing first/intermediate/final-manifest observations | Bounded gap feedback and recoverable incomplete conflict; no false Completed. |
| Manifest count differs from last / negative values | Invalid manifest; no completion or accepted key. |
| Complete dataset with a shorter/longer declared count | Conflict; neither discard extra points nor guess the final length. |
| New points after Completed upload | Conflict, including new batch identities; exact historical batch replay adds no points. |
| Concurrent different observations/batch versus completion | Atomic consistent winner or recoverable conflict; no partial batch/unverified completed set. |
| Concurrent activity discard/completion | Revalidate write eligibility at commit; stale precheck cannot admit a post-terminal new write. |
| Lost response/restart/unknown commit result | Durable accepted outcome recoverable using the same identity; no blind reapply or claim of rollback. |
| Cancellation before commit / after uncertain acknowledgement | No partial accepted success; later identical retry determines committed facts. |
| No upload / many missing ranges / huge sparse sequence | Bounded response/work; zero points is not inferred Completed and no exhaustive missing-number array. |
| Invalid cursor / read during ingestion | Safe validation; stable-data traversal only, no promised changing-data snapshot. |
| Rate limit / malformed request / temporary or unknown fault | Established safe error/trace/retry guidance; no GPS payload leakage or accepted key reservation. |

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: All tracking operations MUST require a trusted authenticated user with active registered local identity and existing athlete profile, reusing existing eligibility without implicit registration or new sign-in/scopes.
- **FR-002**: The requested activity MUST be owned by the current athlete. Ownership inputs MUST be rejected; absent/foreign activity outcomes MUST be indistinguishable before any receipt/progress/point disclosure, including replay.
- **FR-003**: New batches MUST be permitted for InProgress, Paused and Processing activities only while their track upload is Receiving. Completed/Discarded activities MUST reject genuinely new ingestion.
- **FR-004**: New batch/completion writes MUST coordinate with concurrent activity eligibility changes and revalidate eligibility at commit; an earlier nonterminal observation alone MUST NOT authorize a later post-terminal write. Existing ownership/module integration rules MUST remain intact.
- **FR-005**: Track upload status MUST be independent Receiving/Completed. Tracking MUST NOT change activity lifecycle, ownership, start/finish or lifecycle durations; no Processing→Completed transition, processing job or worker is introduced.
- **FR-006**: Each immutable accepted point MUST retain activity association, positive acquisition sequence, latitude, longitude, observation time and optional altitude/accuracy/speed/heading; reception time MUST be recorded separately, not substituted for observation time.
- **FR-007**: Latitude MUST be within[-90,90], longitude within[-180,180] and all supplied numbers finite. Geographic meaning and accepted coordinate precision MUST round-trip without unnecessary rounding, clamping or swapped axes.
- **FR-008**: Optional accuracy MUST be finite/nonnegative and optional altitude finite. Poor accuracy MUST NOT automatically erase otherwise valid observations or be represented as an accuracy guarantee.
- **FR-009**: Optional speed MUST be finite/nonnegative; optional heading MUST be finite and within[0,360). Reported speed/heading MUST NOT be converted into authoritative running metrics.
- **FR-010**: Points, retrieval and acknowledgements MUST NOT fabricate distance, pace, calories, elevation gain, movement analytics or route processing. Paused-period points MUST NOT independently change lifecycle timing.
- **FR-011**: Acquisition sequences MUST start logically at1, be positive and unique per activity. Arrival order MUST NOT determine acquisition order; accepted observations MUST NOT be silently edited, reordered or overwritten.
- **FR-012**: Observation timestamps MUST use explicit offset/UTC, preserve accepted fractional precision and be nondecreasing in sequence order among known observations, including across batches and insertion into gaps. Equal times MAY occur; contradictory incoming batches MUST be rejected atomically.
- **FR-013**: New points MUST be validated against known activity start/finish and reception-clock tolerance. Old ordered uploads MUST have no arbitrary offline-age cutoff. Tolerances MUST be explicit and tested; impossible incoming dates MUST be rejected without logging the attempted location/time payload.
- **FR-014**: When points were accepted while the final activity interval was not known and later Finish contradicts them beyond tolerance, those immutable observations MUST be retained and explicitly classified as outside the final interval. This classification MUST be available with bounded owner-authorized route/progress information and to future route processing, without changing raw point values, original reception metadata or previously accepted acknowledgements. These retained points MUST remain included in the unique stored count and full manifest sequence/count verification; their classification alone MUST NOT prevent upload completion when the manifest is complete and other eligibility rules hold. They MUST NOT be presented as valid movement/performance evidence. Genuinely new observations outside already known boundaries remain rejected under FR-013; no Activity lifecycle change, silent point correction/deletion or processing worker is introduced.
- **FR-015**: Batches MUST contain1–100 points by default, respect a documented configurable maximum within a hard100-point bound and a bounded body size. Empty or partly invalid batches MUST NOT be acknowledged as accepted.
- **FR-016**: A nonempty device-generated batch identifier MUST remain stable across retries. Its durable identity scope MUST be the requested activity plus batch identifier; use in another activity MUST NOT grant access or collide solely because of the same identifier.
- **FR-017**: Exact batch identity MUST compare canonical semantic point content, including sequence, coordinates, all optional metadata and normalized observation time; lexical JSON/numeric/offset spelling MUST NOT falsely create a conflict. Changed accepted content under the same batch identity MUST conflict.
- **FR-018**: Exact accepted retries MUST recover the original accepted acknowledgement and count, explicitly identifying replay, without inserting points or advancing timestamps/progress. Current eligibility/ownership still apply, while checks intended solely for new writes MUST NOT invalidate a read-only historical replay.
- **FR-019**: A new batch containing already stored sequences with identical semantic content MUST accept those observations without reinserting or modifying them and MUST atomically store its valid new observations. acceptedPointCount MUST equal all unique sequence entries recognized in the accepted batch, including identical existing entries; receivedPointCount MUST count unique stored points and increase only for newly inserted observations. A batch containing only identical existing observations MAY be accepted without increasing that count. Conflicting content at any existing sequence MUST reject the entire new batch, including all proposed new points and its receipt. Duplicate sequences within a single batch remain invalid under FR-020.
- **FR-020**: Every batch MUST have unique sequences within itself; any invalid point or sequence conflict MUST reject the complete new batch with no partial new points, accepted batch identity or progress change.
- **FR-021**: Valid batches with nonconsecutive/interleaved sequence ranges MUST be accepted in any arrival order while Receiving; a missing predecessor MUST NOT block later valid points. Reconciliation MUST permit uploading only missing subsets.
- **FR-022**: Accepted batch metadata, newly inserted points, replay outcome and synchronization progress MUST become durable atomically before success. Concurrent duplicate/conflicting submissions and before/after-commit failures MUST preserve one consistent acknowledged history, not trigger hidden reapply.
- **FR-023**: Synchronization status MUST report activity identifier, upload status, unique received-point count, highest received sequence, bounded missing ranges, truncation indicator, last accepted reception time and nullable completed time. Highest sequence MUST NOT imply final route length or Completed.
- **FR-024**: Missing ranges MUST describe absent sequences from1 through the current highest, or the declared manifest end during completion validation, without unbounded per-number enumeration. Large responses MUST be capped and explicitly indicate truncation; completion MUST verify the whole manifest even when feedback is truncated.
- **FR-025**: With no tracking record, owned reads MUST return logical Receiving/count0/highest0/null reception and completion times/empty ranges and empty points, without writing state. An untouched activity MUST NOT appear as a completed empty upload.
- **FR-026**: Explicit upload completion MUST require a nonempty stable completion operation identifier, nonnegative expected count and last sequence. For nonempty routes, declared count MUST equal last sequence and the unique stored route MUST contain exactly1 through that last sequence, with no missing or extra observations.
- **FR-027**: New upload completion MUST be allowed only for an owned Processing activity; declared final interval consistency MUST follow FR-013/FR-014. Other activity states MUST NOT newly complete tracking.
- **FR-028**: Explicit count0/last0 MUST permit completion for an otherwise eligible run with zero stored points, creating no fabricated GPS observations. It MUST conflict if stored points contradict the empty declaration.
- **FR-029**: Missing data or a stored count/range inconsistent with the manifest MUST yield a recoverable conflict with bounded gap information, leave Receiving intact and accept/reserve no completion identity. Invalid manifest structure/values MUST yield semantic validation, not silently defaulted completion.
- **FR-030**: Exact accepted completion identity/content retries MUST return the original final summary and completion time without repeated effects. Changed content under that identity or a different manifest after completion MUST conflict. Accepted batch/completion recognition MUST survive service restart without expiry in this feature.
- **FR-031**: Completed uploads MUST be immutable to genuinely new point/batch insertions. A new completion identity after finalization MUST NOT replace the accepted manifest or completion time; exact existing accepted retries remain historical reads.
- **FR-032**: Batch insertion and upload completion MUST be coordinated atomically so no acknowledged Completed dataset contains an unverified point or subsequently gains points. A losing operation MUST return a documented recoverable conflict or accepted historical replay without partial progress.
- **FR-033**: Owned point retrieval MUST use ascending sequence order and opaque cursor pages, default100/max500, with activity identifier/items/nextCursor/hasMore and original observation fields; no unbounded whole-route response or calculated performance metrics.
- **FR-034**: Cursors MUST be bounded, tamper-resistant and bound to eligible owner/activity, remain usable across restart and permit valid page-size changes. Stable data MUST traverse once without omissions/duplicates; changing Receiving data MUST NOT be described as a complete snapshot.
- **FR-035**: Expected syntax, semantic, authentication, ownership, lifecycle, batch/point/completion, concurrency, size, rate and dependency failures MUST use the existing centralized safe error document and trace reference. New tracking codes MUST use lowercase snake_case; established shared codes/statuses/type conventions and response/header ownership MUST remain unchanged.
- **FR-036**: Configurable rate and request-size limits MUST bound abuse while allowing ordered bounded offline uploads and safe identical retries after backoff. A limited/rejected request MUST NOT reserve an accepted batch/completion key.
- **FR-037**: Private responses MUST retain established no-store protections; diagnostics MUST exclude raw coordinates/route arrays/bodies, tokens, credentials, queries and raw unexpected exceptions. Aggregate accepted/rejected/replay/point/incomplete/completed counts and ingestion latency MUST remain traceable without location-bearing metric labels.
- **FR-038**: Existing SPEC001–004 functionality, the revised one-InProgress/Paused policy, ownership boundaries and accepted data MUST remain operational. GPS uploads to an older Processing run MUST NOT block or mutate another run or recreate existing foundation/authentication/error systems.
- **FR-039**: Every boundary, chronology, privacy, out-of-order, missing-range, empty-manifest, replay, concurrency, cancellation and uncertain-commit scenario MUST receive meaningful automated coverage. Durable geographic round-trip, uniqueness, migrations and cross-session acknowledgement recovery MUST use real persistence behavior rather than successful placeholders.
- **FR-040**: Routine ingestion, synchronization feedback and paginated retrieval MUST remain bounded by batch/page/range limits as route history grows; retrieving one page or acknowledging one batch MUST NOT require materializing the entire route or enumerating every missing sequence individually.

### Failure outcomes and compatibility

The original source's uppercase labels and example problem URL are normalized to the previously confirmed shared contract. Existing authentication_required401, access_denied/identity_disabled403, identity_registration_required409, athlete_not_found/activity_not_found404, invalid_request400, unsupported_media_type415, payload_too_large413, rate_limit_exceeded429, service_unavailable503 and internal_error500 remain unchanged.

| Tracking failure | Outcome |
| --- | --- |
| Invalid coordinates | invalid_gps_coordinates422 |
| Invalid observation timestamp or known chronology | invalid_gps_timestamp422 |
| Invalid batch metadata/content/empty batch | invalid_track_batch422 |
| Too many batch points | track_batch_too_large413 |
| Same activity+batch identity, changed content | track_batch_conflict409 |
| Existing sequence with different point content | track_point_conflict409 |
| Genuinely new write after upload completion / conflicting completion identity or manifest | track_upload_already_completed409 |
| Missing observations or actual route incompatible with declared count/range | track_incomplete409 with bounded ranges/truncation information |
| New ingestion/completion in a disallowed activity state | Existing invalid_activity_state409 |
| Known losing concurrent upload change | track_concurrency_conflict409 |
| Invalid completion manifest/page/cursor values | Existing validation_error422 |

A genuinely malformed request remains400; semantic defects remain422 except explicitly supplied size/conflict cases. Missing-sequence information contains only bounded integer ranges, never coordinates. An exact historical acknowledgement is not new ingestion. Only currently eligible owners may retrieve it. One safe error body is produced when a body is appropriate; relevant shared challenge/retry/status headers are preserved. Technical mapping/writing remains planning work, not a second error framework.

### Key Entities *(include if feature involves data)*

- **GPS observation**: Immutable activity-scoped acquisition sequence, latitude/longitude, optional reported altitude/accuracy/speed/heading, device observation time and distinct reception metadata. No derived performance metrics.
- **Accepted GPS batch**: Activity-scoped stable client identity, semantic point content, original acknowledgement and reception metadata sufficient for permanent retry recognition. It may contain nonconsecutive sequences; it never authorizes ownership.
- **Track upload**: Independent Receiving/Completed synchronization state for one activity, unique count/highest sequence/progress, completion metadata and revision needed for consistency; not a RunningActivity lifecycle state.
- **Completion manifest/outcome**: Stable activity-scoped completion identity, expected count/last sequence and immutable verified summary/completion time. Explicit0/0 represents an empty upload.
- **Synchronization progress**: Known count/highest, bounded ordered missing ranges and truncation flag; unknown final length remains distinct from verified completion.
- **Route page/cursor**: Private ordered observation subset and bounded opaque owner/activity continuation; stable completed data can be traversed completely without modifying it.
- **Owned activity eligibility**: Trusted athlete association, current activity status and lifecycle boundaries supplied through the existing capability's public application integration boundary; no client owner or cross-module private-store access.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every valid1–100-point acceptance case yields one durable whole-batch acknowledgement; any invalid-item case yields zero new points, zero accepted batch records and zero progress advance.
- **SC-002**: Boundary cases at latitude±90, longitude±180, zero accuracy/speed and heading0 succeed where otherwise valid; out-of-range/nonfinite values and heading360 fail atomically. Read-back coordinates preserve their original geographic meaning without swapping axes.
- **SC-003**: Twenty simultaneous identical batch submissions create one accepted batch effect; all eligible exact retries across sessions recover the same identity/count, with zero duplicate observations and no overwritten metadata. A new batch with2 identical existing observations and3 new observations acknowledges5 and adds exactly3 unique points; its exact replay adds0. A conflicting observation rejects all proposed new points in that batch.
- **SC-004**: Twenty competing conflicting writes to the same activity/sequence never acknowledge two different observations for that sequence; every losing batch leaves no partial accepted facts.
- **SC-005**: Uploading1–1000 observations in reverse batch order reconstructs acquisition sequences1–1000; missing initial/intermediate ranges appear accurately and disappear after valid repair without requiring the whole route to be resent.
- **SC-006**: More than100 missing ranges returns no more than100 ordered ranges with truncation indicated; repeated repair/status refresh can expose every remaining gap, and truncated feedback never causes false completion.
- **SC-007**: Manifest completion succeeds exactly for eligible verified1–N routes or explicit empty0/0; every missing/extra/count-mismatch case remains Receiving with no accepted completion effect. Previously accepted points outside a later-known final interval are retained/classified and included in the verified count; their classification alone does not block an otherwise valid completion. Genuinely new points outside known boundaries are still rejected.
- **SC-008**: Twenty simultaneous matching completion retries converge on one immutable completion time/summary. Completion versus batch insertion never leaves a completed dataset with later or unverified points.
- **SC-009**: In the delayed offline acceptance flow, lifecycle Finish→Processing, out-of-order GPS batches, gap repair and explicit track completion succeed after restart while the activity itself remains Processing and a newer activity may remain active unchanged.
- **SC-010**: Traversing at least1001 stable points through default100-point pages returns each once in ascending sequence; limits1/500 work, limits above500 and forged owner/activity cursors fail, and a valid cursor continues on another service session.
- **SC-011**: Every anonymous/inactive/unregistered/missing-profile/foreign-activity acceptance case is denied with zero unauthorized writes or disclosed private points/progress/receipts. Unauthorized/error responses and all diagnostic output contain zero seeded coordinate/token/credential/query/exception sentinels; successful owner-authorized retrieval returns the requested coordinates.
- **SC-012**: Every documented error/size/rate/dependency category produces its canonical safe traceable outcome once when applicable, and rejected limited/invalid requests remain retryable without accepted-key reservation.
- **SC-013**: Both before-commit and after-real-commit interruption cases resolve by explicit identical retry: either one durable acknowledged batch/completion or no accepted effect, never partial acknowledged data or hidden overwrite. Original outcomes remain recoverable across independent service sessions.
- **SC-014**: All required domain/application/infrastructure/privacy/architecture and prior SPEC001–004 regression checks pass before implementation is complete. No placeholder success, fabricated GPS metrics, background job or activity processing completion is counted as a delivered capability.

## Assumptions

- This invocation creates specification artifacts only: no production code, technical plan/tasks, migration, database/provider/key change or runtime certification. All original technical constraints/four supplied interface contracts remain verbatim in source-request.md for planning.
- Source stories are preserved by intent: uploading, offline repair, duplicate safety, explicit completion, location privacy and owned retrieval. Privacy is a blocking P1 concern; retrieval is P2. No mobile GPS acquisition/local-storage/Flutter implementation, streaming, map rendering, route simplification, sharing, statistics, distance/pace/calories/elevation analytics, broker/cache, microservices or route-processing worker is included.
- Existing active registered identity/profile resolution and owned-activity verification are reused. New tracking writes revalidate lifecycle eligibility at commit through approved module integration; the mechanism belongs to planning. Tracking never modifies another capability's private persistence or inserts GPS collections into the activity object.
- Only InProgress/Paused occupy the activity-recording slot, as revised in SPEC-004. Multiple Processing activities may independently receive/complete their GPS uploads while a newer run is active. Upload Completed is unrelated to activity Completed; future SPEC-006 owns processing, including no-GPS handling.
- For new observations, default consistency tolerance is5seconds before known start/after known finish and5minutes ahead of batch reception. These explicit proposed defaults are validated in planning; no arbitrary maximum offline age. Points accepted before finish was known are retained and classified under FR-014 if later contradicted; an otherwise complete manifest may finalize with them included. No cross-run chronology or assumed movement during pauses.
- Timestamp inputs use explicit offset/Z normalized to UTC and preserve microsecond-representable instants consistently with SPEC-004. Nonzero finer precision is rejected, never silently rounded. Sequence order requires nondecreasing observation times across existing predecessor/successor observations, not HTTP arrival order. No silently timestamp-sorted rewrite.
- Canonical batch content is the set of sequence-keyed point values sorted by sequence for comparison. Equivalent JSON property/array order, finite numeric spelling and equivalent offsets do not change identity; omitted/null optional metadata both mean absent, and numeric negative zero equals zero. No coordinate rounding beyond the accepted numeric representation. All actual coordinate values remain private.
- Batch identities scope to activity+batchId; completion identities scope to activity+completionOperationId. Rejected attempts accept/reserve neither key. Accepted facts/outcomes have no TTL in this feature; eventual retention/deletion policy must preserve safe deduplication and remains a production-release input.
- New write state checks follow current authorization/ownership and accepted-receipt recognition. Exact batch/completion replays remain read-only historical outcomes even if later upload/activity state would reject a new write; missing/disabled user or foreign ownership never bypasses authorization. New batch IDs after upload Completed conflict even if proposed point content happens to match. A new completion ID after finalization conflicts rather than replacing the accepted identity, even with the same manifest; retry the original accepted ID.
- New-batch acknowledgement has activityId/batchId/acceptedPointCount/status Accepted/alreadyProcessed=false; exact replay has alreadyProcessed=true and original count. acceptedPointCount includes all unique sequence entries recognized in that batch; receivedPointCount counts unique stored observations. For example, a new batch with2 identical existing points and3 new points acknowledges5, adds3 unique points, and its exact replay adds0. Original point reception/metadata remain unchanged. Completion200 returns activityId/uploadStatus Completed/verified receivedPointCount/stable completedAtUtc; HTTP contract details remain in the original source.
- Missing feedback defaults to first100 ascending disjoint inclusive ranges with missingRangesTruncated when more exist; no exhaustive individual-number list. Normal status covers1..highest, including initial gaps, with no claimed final end. Completion checks the declared end and rejects extra stored points; complete validation is not limited by feedback truncation.
- Batch maximum defaults100 and is configurable downward within1–100; body cap default256KiB, with stricter deployment limits documented. Point-page default100/max500. Raw cursor cap4096bytes; within-bound invalid token/shape/owner/activity is semantic validation, raw oversize is malformed-request rejection. Reuse durable private cursor protections without inventing ephemeral-process secrets or changing prior cursor formats.
- Tracking batch/complete mutations default to a separate configurable600-requests/minute user budget and tracking queries120/minute, zero queue and established safe retry guidance. These are MVP defaults for bounded batch synchronization, not a global distributed quota or capacity SLA. A valid backlog may require backoff over multiple windows; no unbounded burst exemption is inferred.
- During Receiving, late lower sequences can change what earlier pages would contain; restart traversal/use synchronization status when reconciling. Stable-data no-omission guarantees apply when the matching data is unchanged, particularly after verified Completed. Reading status/pages creates no tracking state, progress or lifecycle write.
- Low-quality finite accuracy and reported metadata are retained as observations rather than GPS-derived movement or athletic truth. Classification of previously accepted final-period contradictions is contextual information separate from immutable raw observations and accepted replay snapshots. It is exposed only through bounded owner-authorized information/future-processing input; it is not route analytics or a processing-worker promise. Exact historical retries still compare original semantic point facts, not a later contextual classification.
- Production HTTPS, private location access, safe diagnostics, appropriate encryption and retention/deletion/backup policies follow the constitution. No legal retention period or production uptime/throughput SLA is invented here. Detailed aggregation, transaction, geographic persistence and deployment choices belong to plan/ADR; the existing four-project solution and migrations are extended, not recreated.
