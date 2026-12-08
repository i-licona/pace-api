# SPEC-004: Running Activities Management

**Project:** PACE — I'm Talking About Running  
**Feature ID:** 004-running-activities  
**Priority:** Critical  
**Status:** Proposed  
**Architecture:** Clean Architecture + DDD + CQRS  
**Framework:** .NET 10  
**Database:** PostgreSQL  
**API:** ASP.NET Core Minimal APIs  
**Error Contract:** RFC 7807-compatible Problem Details  
**Dependencies:** SPEC-001, SPEC-002, SPEC-003

---

# 1. Objective

Implement the Running Activities Management module for PACE.

This feature must allow authenticated athletes to create, pause, resume, finish, discard, retrieve, and list their running activities.

The module must establish the domain lifecycle and consistency rules that will support GPS tracking, route processing, and running statistics in future specifications.

The implementation must preserve the existing Clean Architecture, Domain-Driven Design, CQRS, authorization, persistence, and centralized error-handling conventions.

The system must support delayed and retryable mobile operations, allowing the Flutter application to eventually synchronize activity lifecycle changes performed while offline.

---

# 2. Business Context

PACE is a mobile-first running platform.

An athlete must be able to record a running activity without depending on uninterrupted internet connectivity.

The Flutter application will be responsible for immediate local recording and real-time user interaction.

The backend will be responsible for:

- Establishing authoritative activity ownership.
- Persisting the activity lifecycle.
- Validating activity state transitions.
- Preventing invalid or duplicate operations.
- Maintaining consistent activity timing information.
- Supporting delayed synchronization.
- Preparing activities for future GPS-based processing.
- Providing secure activity history and details.

An activity must remain associated with its original athlete throughout its lifecycle.

---

# 3. Scope

## 3.1 Included

Implement:

1. Running Activity aggregate root.
2. Activity lifecycle state machine.
3. Create and start activity.
4. Pause activity.
5. Resume activity.
6. Request activity finalization.
7. Discard activity.
8. Retrieve activity details.
9. Retrieve paginated activity history.
10. Athlete ownership validation.
11. Activity timing management.
12. Activity pause interval tracking.
13. Client-generated activity IDs.
14. Idempotent lifecycle operations.
15. Optimistic concurrency.
16. Offline synchronization compatibility.
17. Domain invariants.
18. Application commands and queries.
19. FluentValidation integration.
20. PostgreSQL persistence.
21. EF Core mappings and migrations.
22. Problem Details integration.
23. Structured logging and tracing.
24. Unit tests.
25. Integration tests.
26. Architecture tests.
27. OpenAPI documentation.

## 3.2 Excluded

Do not implement:

- GPS coordinate collection.
- GPS point persistence.
- GPS batch ingestion.
- Route visualization.
- Distance calculation.
- Average pace calculation.
- Calories calculation.
- Elevation analysis.
- Heart rate tracking.
- Running statistics aggregation.
- Activity sharing.
- Social feed.
- Challenges.
- Leaderboards.
- Training plans.
- Live tracking.
- WebSockets.
- SignalR.
- Kafka.
- RabbitMQ.
- Redis.
- A complete route-processing worker.

Those capabilities belong to future specifications.

---

# 4. Clean Architecture Requirements

## AR-001: Project Structure

Use the existing projects:

- Pace.Domain
- Pace.Application
- Pace.Infrastructure
- Pace.Api

Do not recreate the solution or introduce new production projects.

## AR-002: Domain

Pace.Domain must own:

- Activity aggregate.
- Activity lifecycle rules.
- Activity status.
- Activity timing invariants.
- Pause interval concepts.
- Activity-related value objects.
- Relevant domain events.

Domain must not reference Infrastructure, EF Core, ASP.NET Core, or HTTP concepts.

## AR-003: Application

Pace.Application must implement:

- StartActivityCommand.
- PauseActivityCommand.
- ResumeActivityCommand.
- FinishActivityCommand.
- DiscardActivityCommand.
- GetActivityQuery.
- GetActivityHistoryQuery.
- Associated handlers.
- Validators.
- Application DTOs.
- Persistence interfaces.

Use existing application result/error conventions.

Handlers must not access HttpContext or JWT claims directly.

## AR-004: Infrastructure

Pace.Infrastructure must implement:

- Activity persistence.
- Activity lifecycle event persistence when needed.
- EF Core configurations.
- Database constraints.
- Optimistic concurrency.
- Idempotency persistence.
- Database migrations.
- Repository implementations.

Infrastructure must not own activity business rules.

## AR-005: Presentation

Pace.Api must expose versioned Minimal API endpoints.

Endpoints must remain thin.

Endpoints must delegate business operations to Application.

All applicable failures must use the existing centralized Problem Details infrastructure.

---

# 5. Activity Domain Model

## DR-001: Activity Aggregate Root

Create a RunningActivity aggregate root.

Suggested attributes:

| Attribute | Type | Required |
|---|---|---|
| Id | Guid | Yes |
| AthleteId | Guid | Yes |
| Status | ActivityStatus | Yes |
| StartedAtUtc | DateTime | Yes |
| FinishedAtUtc | DateTime? | No |
| MovingTimeSeconds | Long | Yes |
| ElapsedTimeSeconds | Long | Yes |
| TotalPausedSeconds | Long | Yes |
| CreatedAtUtc | DateTime | Yes |
| UpdatedAtUtc | DateTime | Yes |
| Version | Guid | Yes |

Duration fields must represent persisted, authoritative elapsed-time calculations based on accepted lifecycle events.

A currently active or paused activity may expose durations calculated as of a specified instant rather than requiring database updates every second.

ElapsedTimeSeconds and MovingTimeSeconds must not become negative.

## DR-002: Activity Status

Define:

- InProgress
- Paused
- Processing
- Completed
- Discarded

Do not add additional states unless explicitly justified.

## DR-003: Initial State

A newly created running activity must start in the InProgress state.

Creation must define StartedAtUtc.

A running activity must have exactly one owner.

The owner cannot change.

## DR-004: Valid State Transitions

The following transitions are allowed:

| Current State | Action | New State |
|---|---|---|
| New | Start | InProgress |
| InProgress | Pause | Paused |
| Paused | Resume | InProgress |
| InProgress | Finish | Processing |
| Paused | Finish | Processing |
| InProgress | Discard | Discarded |
| Paused | Discard | Discarded |
| Processing | MarkProcessed | Completed |

The Processing → Completed transition is reserved for the future route-processing capability.

The MarkProcessed operation must not be exposed as a public mobile endpoint.

Completed and Discarded are terminal states.

## DR-005: Invalid State Transitions

The domain must reject invalid state changes.

Examples:

- Resume an InProgress activity.
- Pause an already Paused activity as a new operation.
- Pause a Completed activity.
- Resume a Discarded activity.
- Finish a Discarded activity.
- Discard a Completed activity.
- Change the owner of an activity.
- Apply lifecycle events after finalization.

An exact retry of an already accepted operation must be handled using the idempotency mechanism rather than being treated as a new transition.

## DR-006: Activity Timing

Every activity must preserve:

- Original start time.
- Accepted pause times.
- Accepted resume times.
- Finalization time.
- Total elapsed time.
- Total paused time.
- Moving time.

Elapsed time is the time between accepted start and finish timestamps, or between start and the requested observation time for an unfinished activity.

Paused time is the sum of accepted pause intervals.

Moving time is elapsed time minus paused time.

If the activity ends while paused, the last pause interval must close at the accepted finish timestamp.

Moving time must never exceed elapsed time.

## DR-007: Time Representation

All persisted timestamps must use UTC.

Lifecycle timestamps must be represented using DateTimeOffset or a consistently enforced UTC DateTime convention.

The design must clearly distinguish:

- Event occurrence time reported by the client.
- Event reception time recorded by the server.

The backend must not assume that a delayed offline request occurred at the time it was received.

## DR-008: Client Event Time Validation

Lifecycle event timestamps must satisfy:

- A valid UTC representation.
- Chronological ordering within the activity.
- No negative intervals.
- No conflicting timestamps for the same logical event.
- A documented policy for excessive future timestamps.
- A documented policy for suspicious or unreasonable time gaps.

The backend must preserve sufficient metadata to audit accepted client-reported timestamps.

Client timestamps cannot be considered cryptographically trustworthy.

Do not claim that client-reported running times are fraud-proof.

## DR-009: Pause Intervals

The system must represent pause intervals explicitly.

Each interval must have:

- Start timestamp.
- Optional end timestamp.

A Paused activity must have one open pause interval.

An InProgress activity must not have an open pause interval.

Pause intervals must not overlap.

## DR-010: Aggregate Encapsulation

The Activity aggregate must expose explicit domain operations.

Suggested operations:

- Start.
- Pause.
- Resume.
- Finish.
- Discard.

Properties must not expose unrestricted setters.

Domain methods must enforce state transition and timing invariants.

## DR-011: Domain Events

The domain may define:

- ActivityStarted
- ActivityPaused
- ActivityResumed
- ActivityFinishRequested
- ActivityDiscarded

Events must describe completed business facts.

Do not introduce distributed messaging during SPEC-004.

A domain event must not be published externally before the corresponding database transaction is committed.

---

# 6. Athlete Ownership and Authorization

## AU-001: Authentication

All activity endpoints must require valid authentication.

Reuse the authentication mechanisms implemented in SPEC-002.

## AU-002: Athlete Resolution

The backend must resolve the current internal IdentityId.

Using the Athlete module established in SPEC-003, the backend must resolve the corresponding AthleteId through an approved application-level contract.

Activity handlers must not directly query Identity or Athlete database tables outside their ownership boundaries.

## AU-003: Athlete Eligibility

An athlete may create activities only when:

- The internal identity is Active.
- An Athlete profile exists.
- The current user is authorized.

## AU-004: Activity Ownership

Every activity belongs to exactly one athlete.

The Activity owner must be derived from the authenticated application context.

The client must not submit an arbitrary AthleteId.

## AU-005: Access Protection

Users must not retrieve or modify other athletes' private activities.

For activity-ID-based endpoints, inaccessible activity IDs should return 404 to avoid exposing whether another user's activity exists.

## AU-006: Ownership Immutability

AthleteId must not change after activity creation.

---

# 7. Offline-First Requirements

## OF-001: Client-Generated Identifiers

Flutter must be allowed to generate activity UUIDs locally.

The backend must accept valid client-generated UUIDs during activity creation.

An existing activity UUID must not be reassigned to another athlete.

## OF-002: Delayed Synchronization

The API must accept activity lifecycle requests created while the mobile application was offline.

Client event timestamps must remain available for domain timing calculations.

## OF-003: Idempotency

All state-changing endpoints must support safe retries.

Requests must include a stable operation identifier, such as an Idempotency-Key.

An identical retry must not produce duplicate state changes.

A reused idempotency key with a different request payload must be rejected with a deterministic conflict response.

Idempotency records must be scoped to the authenticated identity and operation.

## OF-004: Event Ordering

Activity lifecycle operations must be applied in logical order.

Each lifecycle mutation must include a monotonically increasing client operation sequence number scoped to the activity.

The initial creation must establish the first sequence number.

Subsequent operations must use the next sequence number.

The backend must reject an operation that would create a gap or contradict the persisted state, with a stable error code that allows the mobile client to reconcile.

Older operations already applied must be safely recognized as retries when their identity and payload match.

## OF-005: Offline Conflicts

The system must not silently overwrite conflicting lifecycle history.

Conflicts must return a standardized Problem Details response.

The Flutter client must be able to distinguish:

- A safely accepted retry.
- A missing previous operation.
- A stale operation.
- A true state conflict.

## OF-006: Cross-Device Behavior

An athlete may use multiple devices.

The MVP must enforce at most one non-terminal activity per athlete on the server.

For this rule, InProgress, Paused, and Processing are non-terminal states.

A competing activity creation must return a conflict rather than silently replacing an existing activity.

An offline-created activity conflicting with an existing server activity must remain a reconciliation case; it must not automatically discard or overwrite either activity.

This restriction must be documented as an MVP policy that can be revisited later.

## OF-007: Request Retry Retention

The system must define durable idempotency retention and cleanup rules.

Cleanup must not undermine the permanent uniqueness of an activity identifier.

The relationship between operation sequence, durable lifecycle history, and idempotency records must be explicitly documented.

---

# 8. Application Use Cases

## UC-001: StartActivity

**Actor:** Authenticated athlete.

### Input

- ActivityId generated by the client.
- StartedAtUtc.
- OperationId.
- SequenceNumber.

### Process

1. Resolve authenticated identity.
2. Resolve AthleteId.
3. Verify active identity and athlete profile.
4. Validate request.
5. Verify idempotency.
6. Enforce the single-active-activity policy.
7. Create the Activity aggregate.
8. Persist the activity and operation metadata transactionally.
9. Return the activity representation.

### Errors

- 401 unauthenticated.
- 403 forbidden.
- 404 athlete profile missing.
- 409 active activity already exists.
- 409 activity identifier conflict.
- 422 invalid input.
- 500 unexpected failure.

## UC-002: PauseActivity

### Process

1. Authenticate.
2. Resolve athlete ownership.
3. Validate operation identity and sequence.
4. Retrieve activity.
5. Validate InProgress state.
6. Record pause timestamp.
7. Open a pause interval.
8. Persist changes atomically.
9. Return updated activity.

### Expected Result

Status = Paused.

## UC-003: ResumeActivity

### Process

1. Authenticate.
2. Verify ownership.
3. Validate operation sequence.
4. Retrieve activity.
5. Validate Paused state.
6. Close the current pause interval.
7. Transition to InProgress.
8. Persist changes.
9. Return updated activity.

### Expected Result

Status = InProgress.

## UC-004: FinishActivity

### Process

1. Authenticate.
2. Verify ownership.
3. Validate operation identity and sequence.
4. Retrieve activity.
5. Validate InProgress or Paused state.
6. Calculate elapsed, paused, and moving time from accepted lifecycle events.
7. Set FinishedAtUtc.
8. Transition to Processing.
9. Persist the transition.
10. Return the updated activity.

### Expected Result

Status = Processing.

The endpoint must not fabricate distance, pace, or GPS-derived metrics.

The activity may remain in Processing until the future processing capability from SPEC-006 is implemented.

This pending state must be documented as an intentional interim limitation, not represented as successfully processed.

## UC-005: DiscardActivity

### Process

1. Authenticate.
2. Verify ownership.
3. Validate operation identity and sequence.
4. Retrieve activity.
5. Verify that discarding is allowed.
6. Transition to Discarded.
7. Persist the change.
8. Return the updated state.

### Expected Result

Status = Discarded.

Discarding must be a logical state transition.

Physical deletion is outside this specification.

## UC-006: GetActivity

### Process

1. Authenticate.
2. Resolve AthleteId.
3. Retrieve the activity by ID and owner.
4. Return the activity details.

### Expected Result

A private activity representation.

## UC-007: GetActivityHistory

### Process

1. Authenticate.
2. Resolve AthleteId.
3. Validate pagination and filters.
4. Retrieve the current athlete's activities.
5. Return a paginated result.

The query must not return other athletes' activities.

---

# 9. API Endpoints

All endpoints must use `/api/v1`.

## API-001: Start Running Activity

**POST /api/v1/activities**

Request:

```json
{
  "activityId": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "startedAtUtc": "2026-11-30T12:00:00Z",
  "operationId": "28f6bf5e-615e-48db-900d-c65a0ec1fe81",
  "sequenceNumber": 1
}
```

Response:

HTTP 201 Created.

```json
{
  "id": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "status": "InProgress",
  "startedAtUtc": "2026-11-30T12:00:00Z",
  "finishedAtUtc": null,
  "elapsedTimeSeconds": 0,
  "movingTimeSeconds": 0,
  "totalPausedSeconds": 0
}
```

The backend must distinguish first creation from a safely replayed request.

## API-002: Pause Activity

**POST /api/v1/activities/{id}/pause**

Request:

```json
{
  "operationId": "a5c9470c-6644-46b0-b88e-e544ce565c30",
  "sequenceNumber": 2,
  "occurredAtUtc": "2026-11-30T12:15:00Z"
}
```

Response: HTTP 200 OK.

Status: Paused.

## API-003: Resume Activity

**POST /api/v1/activities/{id}/resume**

Request:

```json
{
  "operationId": "bb8d67cc-c320-407e-a367-c555c871b66c",
  "sequenceNumber": 3,
  "occurredAtUtc": "2026-11-30T12:20:00Z"
}
```

Response: HTTP 200 OK.

Status: InProgress.

## API-004: Finish Activity

**POST /api/v1/activities/{id}/finish**

Request:

```json
{
  "operationId": "c64199af-6a49-49a3-a82f-95e16a3a617c",
  "sequenceNumber": 4,
  "occurredAtUtc": "2026-11-30T12:45:00Z"
}
```

Response: HTTP 202 Accepted.

Status: Processing.

The response must clearly indicate that final processing is pending.

No processing job may be claimed to have been scheduled unless a durable processing mechanism actually exists.

## API-005: Discard Activity

**POST /api/v1/activities/{id}/discard**

Request:

```json
{
  "operationId": "5faed1a1-c7f9-46cd-bf35-136032ab8ab8",
  "sequenceNumber": 2,
  "occurredAtUtc": "2026-11-30T12:10:00Z"
}
```

Response: HTTP 200 OK.

Status: Discarded.

## API-006: Get Activity

**GET /api/v1/activities/{id}**

Response: HTTP 200 OK.

Return:

- Id.
- Status.
- StartedAtUtc.
- FinishedAtUtc.
- ElapsedTimeSeconds.
- MovingTimeSeconds.
- TotalPausedSeconds.
- CreatedAtUtc.
- UpdatedAtUtc.

For ongoing activities, the response must document the time at which duration values were calculated.

## API-007: Activity History

**GET /api/v1/activities?limit=20&cursor=...**

Supported filters:

- Status.
- Start date range.

Requirements:

- Cursor-based pagination.
- Default limit: 20.
- Maximum limit: 100.
- Stable ordering by StartedAtUtc descending, then Id.
- Ownership enforced.
- Cursor validated.
- No duplicate or missing results under stable data conditions.

Response must include:

- Items.
- NextCursor.
- HasMore.

The cursor must be treated as an opaque client token.

---

# 10. Persistence Requirements

Use PostgreSQL and EF Core.

Suggested logical schema:

`activities`

## 10.1 Activities Table

Suggested columns:

- id UUID PRIMARY KEY.
- athlete_id UUID NOT NULL.
- status VARCHAR NOT NULL.
- started_at_utc TIMESTAMPTZ NOT NULL.
- finished_at_utc TIMESTAMPTZ NULL.
- elapsed_time_seconds BIGINT NOT NULL.
- moving_time_seconds BIGINT NOT NULL.
- total_paused_seconds BIGINT NOT NULL.
- created_at_utc TIMESTAMPTZ NOT NULL.
- updated_at_utc TIMESTAMPTZ NOT NULL.
- version UUID NOT NULL.
- last_sequence_number BIGINT NOT NULL.

## 10.2 Pause Intervals

Persist pause intervals or equivalent durable lifecycle history sufficient to reconstruct timing.

Suggested columns:

- id UUID.
- activity_id UUID.
- paused_at_utc TIMESTAMPTZ.
- resumed_at_utc TIMESTAMPTZ NULL.

## 10.3 Lifecycle Operations

Persist the operation identity and metadata required for safe retries and offline synchronization.

Suggested fields:

- operation_id UUID.
- activity_id UUID.
- sequence_number BIGINT.
- operation_type.
- occurred_at_utc.
- received_at_utc.
- canonical_request_hash or equivalent.
- persisted outcome metadata.

The application must be able to recognize exact retries without reapplying domain changes.

## 10.4 Database Constraints

Required:

- Primary keys.
- Unique activity IDs.
- Unique operation IDs within the defined idempotency scope.
- Unique activity sequence numbers.
- Referential integrity within the Activities-owned persistence model.
- Indexes supporting athlete history queries.
- Check constraints for non-negative duration values.
- Optimistic concurrency token.

The single non-terminal activity policy must be enforced reliably under concurrent requests, using an appropriate transaction, lock, or database constraint strategy.

Database exceptions must not expose SQL or internal connection details.

## 10.5 Database Ownership

Activities must own its database tables.

Do not directly depend on the internal EF Core entities or DbContext of Athletes or Identity.

Use approved application contracts to resolve athlete eligibility.

## 10.6 Migrations

Create version-controlled EF Core migrations.

Preserve migrations from previous specifications.

Do not recreate or reset the database.

---

# 11. Error Handling

The module must reuse the existing centralized global exception-handling and Problem Details infrastructure.

Do not create a second middleware.

All applicable failures must use:

`Content-Type: application/problem+json`

Required fields:

- type.
- title.
- status.
- detail.
- instance.

Required extensions:

- errorCode.
- traceId.

Required error mappings:

| Scenario | HTTP | Error Code |
|---|---|---|
| Missing or invalid token | 401 | UNAUTHORIZED |
| Inactive identity | 403 | FORBIDDEN |
| Activity not found or inaccessible | 404 | ACTIVITY_NOT_FOUND |
| Athlete profile missing | 404 | ATHLETE_NOT_FOUND |
| Existing non-terminal activity | 409 | ACTIVE_ACTIVITY_EXISTS |
| Invalid state transition | 409 | INVALID_ACTIVITY_STATE |
| Activity already finalized | 409 | ACTIVITY_ALREADY_FINISHED |
| Conflicting idempotency key | 409 | IDEMPOTENCY_CONFLICT |
| Missing lifecycle sequence | 409 | ACTIVITY_SEQUENCE_GAP |
| Stale lifecycle sequence | 409 | ACTIVITY_SEQUENCE_CONFLICT |
| Optimistic concurrency conflict | 409 | ACTIVITY_CONCURRENCY_CONFLICT |
| Semantic validation failure | 422 | VALIDATION_ERROR |
| Dependency temporarily unavailable | 503 | SERVICE_UNAVAILABLE |
| Unexpected exception | 500 | INTERNAL_SERVER_ERROR |

Malformed HTTP requests should use 400.

Expected errors must follow the application's established error/result pattern rather than being implemented through repetitive endpoint-specific try/catch statements.

Example:

```json
{
  "type": "https://api.pace.app/problems/invalid-activity-state",
  "title": "Invalid Activity State",
  "status": 409,
  "detail": "A completed activity cannot be resumed.",
  "instance": "/api/v1/activities/54eaa792-a89d-4468-b518-b760a9ab21d2/resume",
  "errorCode": "INVALID_ACTIVITY_STATE",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

Do not determine HTTP status codes by inspecting exception message text.

---

# 12. Security Requirements

## SEC-001: Authentication

All activity endpoints must require authentication.

## SEC-002: Authorization

Ownership must be verified for every activity read or mutation.

## SEC-003: Privacy

Running activities must be private by default.

## SEC-004: Athlete Ownership

AthleteId must come from the authenticated application context.

Never trust a client-provided owner ID.

## SEC-005: Logging

Do not log access tokens, GPS data, or unnecessary personal information.

## SEC-006: Idempotency Scope

An operation identifier from one account must not authorize access to another account's operation result.

## SEC-007: Information Disclosure

An inaccessible activity must not reveal the existence of another athlete's private activity.

## SEC-008: Rate Limiting

Activity mutation endpoints must use reasonable rate limits without interfering with normal offline synchronization and retry workflows.

---

# 13. Testing Requirements

## 13.1 Domain Unit Tests

Test:

1. Starting a new activity.
2. Pausing an active activity.
3. Resuming a paused activity.
4. Finishing an active activity.
5. Finishing a paused activity.
6. Discarding an active activity.
7. Discarding a paused activity.
8. Invalid state transitions.
9. Finalized activity immutability.
10. Pause interval creation.
11. Pause interval closure.
12. Total paused time calculation.
13. Elapsed time calculation.
14. Moving time calculation.
15. Invalid chronological timestamps.
16. Non-negative duration invariants.
17. State ownership invariants.

## 13.2 Application Unit Tests

Test:

1. Athlete resolution.
2. Identity eligibility.
3. Activity ownership.
4. Command validation.
5. Idempotency behavior.
6. Operation sequencing.
7. Concurrent update handling.
8. Missing activity behavior.
9. Expected business conflicts.
10. Query filtering.
11. Pagination behavior.

## 13.3 Integration Tests

Use PostgreSQL Testcontainers.

Verify:

1. Activity creation.
2. Activity persistence.
3. Pause/resume persistence.
4. Finish persistence.
5. Discard persistence.
6. Activity retrieval.
7. Activity history pagination.
8. Athlete ownership enforcement.
9. Unique database constraints.
10. Exact request retries.
11. Conflicting idempotency requests.
12. Out-of-order lifecycle operations.
13. Optimistic concurrency.
14. Concurrent activity creation.
15. Single non-terminal activity policy.
16. Database migrations.
17. Problem Details responses.
18. Authentication integration.
19. Authorization integration.
20. Existing features remain functional.

## 13.4 Architecture Tests

Verify:

- Domain remains independent.
- Application does not depend on Infrastructure.
- Application does not depend on Presentation.
- Infrastructure does not depend on Presentation.
- API endpoints do not access DbContext.
- Domain models do not contain HTTP concepts.
- Application handlers do not return ASP.NET Core ProblemDetails.
- No forbidden cross-module persistence access exists.

## 13.5 Offline Synchronization Tests

Simulate:

- Activity creation while offline.
- Delayed activity synchronization.
- Replayed requests.
- Missing sequence numbers.
- Duplicate operations.
- Out-of-order requests.
- Conflicting device operations.
- Invalid client timestamps.
- Client retry after lost HTTP response.

The system must preserve activity consistency.

---

# 14. Non-Functional Requirements

## NFR-001: Maintainability

Business lifecycle rules must remain in Domain.

## NFR-002: Reliability

State transitions must be atomic and concurrency-safe.

## NFR-003: Offline Compatibility

The API must accept delayed, idempotent mobile lifecycle operations.

## NFR-004: Performance

Activity history queries must be indexed and paginated.

## NFR-005: Security

Activity ownership must be verified on reads and writes.

## NFR-006: Observability

Activity operations must be traceable using structured logs and existing OpenTelemetry instrumentation.

## NFR-007: Testability

Domain lifecycle operations must be testable without starting PostgreSQL.

## NFR-008: Compatibility

SPEC-001, SPEC-002, and SPEC-003 must remain functional.

## NFR-009: Extensibility

Activities must be ready for future integration with GPS Tracking and Route Processing without implementing those capabilities prematurely.

---

# 15. User Stories

## US-001: Start a Run

As an authenticated athlete, I want to start a running activity so that PACE can record my running session.

Acceptance Criteria:

- An activity is created.
- The activity belongs to my profile.
- The initial state is InProgress.
- The start timestamp is persisted.
- Retrying the request does not create a duplicate.

## US-002: Pause a Run

As an athlete, I want to pause an activity when I stop running temporarily.

Acceptance Criteria:

- Only an InProgress activity can be newly paused.
- The pause time is recorded.
- The activity status changes to Paused.
- Exact retries do not create additional pause intervals.

## US-003: Resume a Run

As an athlete, I want to resume a paused activity.

Acceptance Criteria:

- Only a Paused activity can be newly resumed.
- The current pause interval closes.
- The activity returns to InProgress.
- Timing remains consistent.

## US-004: Finish a Run

As an athlete, I want to finish my running activity so that PACE can preserve it for later analysis.

Acceptance Criteria:

- A running or paused activity can be finalized.
- The finish timestamp is stored.
- Elapsed, paused, and moving time are calculated.
- Status changes to Processing.
- Retried requests do not duplicate the transition.
- GPS-based metrics remain pending.

## US-005: Discard a Run

As an athlete, I want to discard a run that I do not want to keep.

Acceptance Criteria:

- An active or paused activity can be discarded.
- The state becomes Discarded.
- The activity cannot be resumed or finalized afterward.
- The database retains sufficient records to enforce consistency.

## US-006: View Running History

As an athlete, I want to view my past activities.

Acceptance Criteria:

- Only my activities are returned.
- Results support cursor pagination.
- Activities are ordered consistently.
- Supported filters work correctly.
- Unauthorized access is denied.

## US-007: View Activity Details

As an athlete, I want to inspect an individual activity.

Acceptance Criteria:

- The activity status is returned.
- Relevant timestamps are returned.
- Timing information is available.
- Other athletes cannot access the activity.

## US-008: Offline Synchronization

As a mobile user, I want my activity operations to synchronize after connectivity is restored.

Acceptance Criteria:

- Client-generated identifiers are supported.
- Duplicate requests are safe.
- Lifecycle operations are validated in order.
- Conflicts are explicitly reported.
- Activity history remains consistent.

---

# 16. Edge Cases

Explicitly handle:

1. Pause before starting.
2. Resume before pausing.
3. Repeated pause.
4. Repeated resume.
5. Finish twice.
6. Discard twice.
7. Resume after finishing.
8. Pause after finishing.
9. Finish after discarding.
10. Discard after finishing.
11. Finish while paused.
12. Invalid timestamps.
13. Negative elapsed time.
14. Overlapping pause intervals.
15. Duplicate activity UUID.
16. Duplicate operation UUID.
17. Same operation ID with different payload.
18. Missing lifecycle operation sequence.
19. Stale lifecycle operation sequence.
20. Concurrent updates.
21. Two active runs on different devices.
22. Delayed offline requests.
23. Lost HTTP response followed by retry.
24. Missing Athlete profile.
25. Suspended identity.
26. Expired authentication.
27. Unauthorized activity access.
28. PostgreSQL unavailable.
29. Cursor tampering.
30. Empty activity history.
31. Invalid pagination limit.
32. Future client timestamps.
33. Server clock versus client clock discrepancies.
34. Activity remaining in Processing until SPEC-006 exists.

Every applicable case must have a documented expected result and automated test coverage.

---

# 17. Prohibited Practices

The implementation MUST NOT:

1. Recreate the solution structure.
2. Reimplement authentication.
3. Modify the Athlete aggregate unnecessarily.
4. Implement lifecycle business rules in API endpoints.
5. Access DbContext directly from business endpoints.
6. Introduce generic repositories.
7. Introduce another exception middleware.
8. Return inconsistent error JSON.
9. Implement GPS ingestion.
10. Implement distance or pace calculation.
11. Introduce Kafka.
12. Introduce Redis.
13. Introduce microservices.
14. Introduce a distributed event broker.
15. Implement social features.
16. Trust client-provided AthleteId.
17. Silently overwrite activity history.
18. Ignore optimistic concurrency.
19. Introduce dependencies from Domain to Infrastructure.
20. Generate placeholder tests.
21. Mark unprocessed activities as Completed merely to satisfy an API response.

---

# 18. Success Criteria

SC-001: Authenticated athletes can start activities.

SC-002: Activities preserve ownership.

SC-003: Pause and resume operations work correctly.

SC-004: Finish transitions activities into Processing.

SC-005: Discard transitions activities into Discarded.

SC-006: Invalid transitions are rejected.

SC-007: Timing calculations are internally consistent.

SC-008: Client-generated activity IDs are supported.

SC-009: Duplicate operations do not produce duplicate changes.

SC-010: Out-of-order lifecycle operations are handled predictably.

SC-011: Concurrent updates preserve consistency.

SC-012: The single non-terminal activity policy is enforced.

SC-013: Activity history supports pagination.

SC-014: Activity details are protected by ownership.

SC-015: All applicable errors use centralized Problem Details.

SC-016: PostgreSQL persistence works correctly.

SC-017: Migrations are created successfully.

SC-018: Unit tests pass.

SC-019: Integration tests pass.

SC-020: Architecture tests pass.

SC-021: Existing SPEC-001 through SPEC-003 functionality remains operational.

SC-022: The application builds successfully.

SC-023: The module is prepared for future GPS Tracking integration.

---

# 19. Definition of Done

SPEC-004 is complete when:

- Activity domain modeling is implemented.
- All public lifecycle endpoints function.
- Domain state transitions are protected.
- Timing calculations are verified.
- Athlete ownership is enforced.
- Offline-compatible operation identities are supported.
- Idempotency is implemented.
- Operation sequencing is enforced.
- Concurrency conflicts are handled correctly.
- Activity history and detail queries work.
- PostgreSQL migrations are included.
- Error responses follow existing Problem Details conventions.
- Unit tests pass.
- Integration tests pass.
- Architecture tests pass.
- OpenAPI documentation is updated.
- Existing features remain functional.
- No GPS processing, route calculations, or unrelated features are introduced.

The implementation must extend the current PACE backend.

It must not recreate the Clean Architecture solution, authentication infrastructure, Athlete module, or global error-handling middleware established by previous specifications.