# SPEC-004 — Running Activities Management

**Project:** PACE — I'm Talking About Running  
**Feature ID:** 004-running-activities  
**Priority:** Critical  
**Status:** Proposed  
**Architecture:** Clean Architecture + DDD + CQRS  
**Technology:** .NET 10, PostgreSQL, EF Core, Minimal APIs  
**Error Handling:** Centralized RFC 7807-compatible Problem Details  
**Dependencies:** SPEC-001, SPEC-002, SPEC-003

---

## 1. Objective

Implement the Running Activities Management module for the PACE backend.

The system must enable authenticated athletes to create, pause, resume, finish, discard, retrieve, and list running activities.

The implementation must provide a consistent lifecycle model, support mobile offline synchronization, enforce athlete ownership, and prevent duplicate or conflicting operations.

GPS tracking, geospatial route processing, distance calculations, and running statistics are outside this specification.

All implementation must comply with the existing PACE Clean Architecture Constitution.

## 2. Scope

### Included

- RunningActivity aggregate root.
- ActivityStatus enumeration.
- Activity lifecycle state machine.
- Start, pause, resume, finish, and discard operations.
- Activity detail retrieval.
- Paginated activity history.
- Athlete ownership.
- Timing calculations based on lifecycle events.
- Client-generated activity identifiers.
- Offline-compatible lifecycle synchronization.
- Persistent operation sequencing.
- Idempotent command processing.
- Optimistic concurrency.
- PostgreSQL persistence.
- EF Core migrations.
- Application commands and queries.
- FluentValidation.
- Centralized Problem Details integration.
- OpenAPI documentation.
- Unit tests.
- Integration tests.
- Architecture tests.

### Excluded

Do not implement:

- GPS ingestion.
- GPS coordinate persistence.
- Route processing.
- Distance calculations.
- Pace calculations.
- Calorie calculations.
- Heart-rate tracking.
- Elevation analysis.
- Statistics aggregation.
- Running challenges.
- Social features.
- Notifications.
- Kafka, RabbitMQ, or Redis.
- Microservices.
- Background route-processing workers.

## 3. Clean Architecture

The existing projects must remain unchanged:

- Pace.Domain
- Pace.Application
- Pace.Infrastructure
- Pace.Api

### Domain

Domain owns:

- RunningActivity aggregate.
- ActivityStatus.
- Pause intervals.
- Activity lifecycle invariants.
- Time-related value objects where justified.
- Domain events when necessary.

Domain must not depend on EF Core, ASP.NET Core, PostgreSQL, or external infrastructure.

### Application

Application owns:

- StartActivityCommand.
- PauseActivityCommand.
- ResumeActivityCommand.
- FinishActivityCommand.
- DiscardActivityCommand.
- GetActivityQuery.
- GetActivityHistoryQuery.
- Handlers.
- Validators.
- Application DTOs.
- Persistence abstractions.
- Idempotency and sequencing orchestration.

Handlers must not depend on HTTP-specific types.

### Infrastructure

Infrastructure owns:

- EF Core persistence.
- Entity configurations.
- Activity repository implementation.
- Idempotency persistence.
- Concurrency handling.
- Migrations.

### Presentation

Pace.Api owns:

- Minimal API endpoints.
- Request/response contracts.
- Authentication and authorization integration.
- HTTP result mapping.
- OpenAPI definitions.

The existing global error handling must be reused.

## 4. RunningActivity Domain Model

Create a RunningActivity aggregate root with:

- Id: Guid.
- AthleteId: Guid.
- Status: ActivityStatus.
- StartedAtUtc: DateTime.
- FinishedAtUtc: DateTime?.
- ElapsedTimeSeconds: long.
- MovingTimeSeconds: long.
- TotalPausedSeconds: long.
- CreatedAtUtc: DateTime.
- UpdatedAtUtc: DateTime.
- Version: Guid.
- LastSequenceNumber: long.

The aggregate must encapsulate state changes and protect its invariants.

Public unrestricted setters are prohibited.

### ActivityStatus

Supported values:

- InProgress.
- Paused.
- Processing.
- Completed.
- Discarded.

The Completed state is reserved for future route processing.

### Valid State Transitions

| Current | Operation | Result |
|---|---|---|
| New | Start | InProgress |
| InProgress | Pause | Paused |
| Paused | Resume | InProgress |
| InProgress | Finish | Processing |
| Paused | Finish | Processing |
| InProgress | Discard | Discarded |
| Paused | Discard | Discarded |
| Processing | MarkProcessed | Completed |

MarkProcessed must not be exposed as a mobile API endpoint.

The final transition will be implemented in a future specification.

### Terminal States

Completed and Discarded are terminal.

A terminal activity cannot be paused, resumed, finished again, or modified through ordinary lifecycle commands.

Exact retries of previously accepted operations must be resolved through persisted idempotency records.

### Active Activity Policy

An athlete may have at most one activity in either:

- InProgress.
- Paused.

Activities in Processing, Completed, or Discarded do not prevent starting another activity.

This rule must be enforced under concurrent requests.

## 5. Activity Timing

The system must preserve:

- Original start timestamp.
- Pause timestamps.
- Resume timestamps.
- Finish timestamp.
- Total elapsed time.
- Total paused time.
- Moving time.

### Elapsed Time

Elapsed time represents the duration between the start and finish of an activity.

For unfinished activities, the API may calculate elapsed time at query time and must document the observation timestamp.

### Paused Time

Paused time is the sum of all pause intervals.

A pause interval contains:

- PausedAtUtc.
- ResumedAtUtc, nullable.

If an athlete finishes a paused activity, the open pause interval must close at the finish timestamp.

### Moving Time

MovingTimeSeconds = ElapsedTimeSeconds - TotalPausedSeconds.

Moving time must never be negative or greater than elapsed time.

These metrics are based on activity lifecycle events, not GPS-derived motion.

The distinction must be clearly documented.

### Timestamp Policy

All timestamps must use UTC.

Persist both:

- Client event occurrence timestamp.
- Server reception timestamp for lifecycle operations.

Delayed offline events must not be assigned the server reception timestamp as their event occurrence time.

The backend must validate timestamp ordering.

Client timestamps are not cryptographically trusted and must be subject to reasonable consistency checks.

## 6. Offline Synchronization

### OF-001: Client-Generated Activity IDs

Flutter must generate a UUID for each activity.

The backend must accept the client-generated identifier.

An existing activity ID must never be reassigned to another athlete.

### OF-002: Operation IDs

Every lifecycle mutation must include a unique OperationId.

Operation IDs must remain stable across retries.

### OF-003: Sequence Numbers

Every activity mutation must include a monotonically increasing SequenceNumber.

Creation starts at sequence 1.

Each subsequent accepted operation must increment the sequence by exactly one.

The server must persist the latest accepted sequence number.

### OF-004: Idempotency

Exact retries must return the previously established operation outcome without executing the domain transition again.

The implementation must compare operation identity and canonical request content.

Reusing an OperationId with a different payload must return a conflict.

Idempotency must be durable, not limited to process memory.

### OF-005: Out-of-Order Operations

An operation with a missing predecessor must be rejected with an explicit sequence-gap error.

An older operation not recognized as an accepted retry must be rejected as stale.

The backend must not reorder or silently apply conflicting lifecycle operations.

### OF-006: Offline Event Timestamps

Offline operations must preserve the occurrence timestamps supplied by Flutter.

The server must record its reception timestamp separately.

The system must reject contradictory chronological sequences.

### OF-007: Multi-Device Conflicts

Concurrent activities from multiple devices must not bypass the single-active-activity policy.

Conflicting operations must produce deterministic errors.

The system must not silently overwrite another device's lifecycle state.

### OF-008: Retry Retention

Persistent lifecycle operation records must retain enough information to recognize historical retries and enforce sequence consistency.

Any eventual cleanup strategy must preserve correctness.

## 7. Application Use Cases

### UC-001: StartActivity

An authenticated athlete starts a running activity.

Input:

- ActivityId.
- StartedAtUtc.
- OperationId.
- SequenceNumber = 1.

Behavior:

1. Validate authentication.
2. Resolve IdentityId.
3. Resolve AthleteId through the existing Athlete application contract.
4. Verify the athlete is eligible.
5. Validate input.
6. Verify idempotency.
7. Enforce the active activity policy.
8. Create the RunningActivity aggregate.
9. Persist the activity and operation metadata atomically.
10. Return the created activity.

Expected response: HTTP 201.

### UC-002: PauseActivity

Input:

- ActivityId.
- OperationId.
- SequenceNumber.
- OccurredAtUtc.

Behavior:

1. Verify athlete ownership.
2. Validate operation identity.
3. Validate sequence order.
4. Verify InProgress state.
5. Open a pause interval.
6. Update status to Paused.
7. Persist changes atomically.

Expected response: HTTP 200.

### UC-003: ResumeActivity

Input:

- ActivityId.
- OperationId.
- SequenceNumber.
- OccurredAtUtc.

Behavior:

1. Verify ownership.
2. Verify operation ordering.
3. Validate Paused state.
4. Close the current pause interval.
5. Update status to InProgress.
6. Persist the transition.

Expected response: HTTP 200.

### UC-004: FinishActivity

Input:

- ActivityId.
- OperationId.
- SequenceNumber.
- OccurredAtUtc.

Behavior:

1. Verify ownership.
2. Validate idempotency and sequence.
3. Verify InProgress or Paused state.
4. Close any open pause interval.
5. Set FinishedAtUtc.
6. Calculate elapsed, paused, and moving time.
7. Transition to Processing.
8. Persist changes.

Expected response: HTTP 202 Accepted.

Processing must remain pending until the route-processing functionality is implemented.

Do not fabricate GPS-based metrics.

Do not claim that a processing job was scheduled unless an actual durable job mechanism exists.

### UC-005: DiscardActivity

Input:

- ActivityId.
- OperationId.
- SequenceNumber.
- OccurredAtUtc.

Behavior:

1. Verify ownership.
2. Validate operation sequence.
3. Verify the activity is InProgress or Paused.
4. Transition to Discarded.
5. Persist changes.

Expected response: HTTP 200.

Discarding must not physically delete the activity.

### UC-006: GetActivity

Retrieve an activity belonging to the current athlete.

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

An inaccessible activity must return HTTP 404.

### UC-007: GetActivityHistory

Retrieve activities owned by the authenticated athlete.

Requirements:

- Cursor-based pagination.
- Stable ordering.
- Status filtering.
- Date-range filtering.
- Maximum page size of 100.
- Default page size of 20.
- Strict ownership enforcement.

## 8. REST API

All endpoints must use `/api/v1`.

| Method | Endpoint | Purpose |
|---|---|---|
| POST | /activities | Start activity |
| POST | /activities/{id}/pause | Pause activity |
| POST | /activities/{id}/resume | Resume activity |
| POST | /activities/{id}/finish | Finish activity |
| POST | /activities/{id}/discard | Discard activity |
| GET | /activities/{id} | Retrieve activity |
| GET | /activities | Retrieve history |

The complete URL prefix is `/api/v1`.

### Start Activity Request

```json
{
  "activityId": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "startedAtUtc": "2026-11-30T12:00:00Z",
  "operationId": "28f6bf5e-615e-48db-900d-c65a0ec1fe81",
  "sequenceNumber": 1
}
```

### Pause Activity Request

```json
{
  "operationId": "a5c9470c-6644-46b0-b88e-e544ce565c30",
  "sequenceNumber": 2,
  "occurredAtUtc": "2026-11-30T12:15:00Z"
}
```

### Resume Activity Request

```json
{
  "operationId": "bb8d67cc-c320-407e-a367-c555c871b66c",
  "sequenceNumber": 3,
  "occurredAtUtc": "2026-11-30T12:20:00Z"
}
```

### Finish Activity Request

```json
{
  "operationId": "c64199af-6a49-49a3-a82f-95e16a3a617c",
  "sequenceNumber": 4,
  "occurredAtUtc": "2026-11-30T12:45:00Z"
}
```

### Activity History

GET /api/v1/activities?limit=20&cursor=...

Response must contain:

- Items.
- NextCursor.
- HasMore.

The cursor must be opaque to clients.

## 9. Persistence

Use PostgreSQL and EF Core.

Logical schema:

`activities`

### Activities Table

Fields:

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

### Activity Pause Intervals

Fields:

- id UUID.
- activity_id UUID.
- paused_at_utc TIMESTAMPTZ.
- resumed_at_utc TIMESTAMPTZ NULL.

### Activity Operations

Fields:

- operation_id UUID.
- activity_id UUID.
- sequence_number BIGINT.
- operation_type VARCHAR.
- occurred_at_utc TIMESTAMPTZ.
- received_at_utc TIMESTAMPTZ.
- request_hash VARCHAR.
- persisted_outcome metadata.

### Required Constraints

- Primary keys.
- Unique activity identifiers.
- Unique operation identity within the defined idempotency scope.
- Unique activity sequence numbers.
- Foreign keys within the Activities schema.
- Non-negative duration constraints.
- Optimistic concurrency token.
- Indexes for history queries.
- Concurrency-safe enforcement of at most one InProgress or Paused activity per athlete.

Consider a PostgreSQL partial unique index to enforce the active activity rule:

UNIQUE athlete_id WHERE status IN ('InProgress', 'Paused').

The exact implementation must be verified against the EF Core mapping and database schema.

### Database Ownership

The Activities module owns its schema.

It must not directly access the private EF Core models or repositories of Identity or Athletes.

Reuse existing application-level integration contracts.

## 10. Error Handling

Reuse the global exception-handling infrastructure from SPEC-002.

The API must return RFC 7807-compatible Problem Details.

Required fields:

- type.
- title.
- status.
- detail.
- instance.

Required extensions:

- errorCode.
- traceId.

### Error Catalog

| Condition | HTTP | Error Code |
|---|---|---|
| Unauthenticated | 401 | UNAUTHORIZED |
| Forbidden | 403 | FORBIDDEN |
| Activity missing/inaccessible | 404 | ACTIVITY_NOT_FOUND |
| Athlete profile missing | 404 | ATHLETE_NOT_FOUND |
| Active activity exists | 409 | ACTIVE_ACTIVITY_EXISTS |
| Invalid state transition | 409 | INVALID_ACTIVITY_STATE |
| Conflicting operation ID | 409 | IDEMPOTENCY_CONFLICT |
| Missing sequence | 409 | ACTIVITY_SEQUENCE_GAP |
| Stale sequence | 409 | ACTIVITY_SEQUENCE_CONFLICT |
| Concurrency conflict | 409 | ACTIVITY_CONCURRENCY_CONFLICT |
| Validation failure | 422 | VALIDATION_ERROR |
| Dependency unavailable | 503 | SERVICE_UNAVAILABLE |
| Unexpected failure | 500 | INTERNAL_SERVER_ERROR |

Malformed HTTP requests must return 400.

Do not implement another error-handling middleware.

Do not use repetitive try/catch blocks inside endpoints.

Do not leak SQL exception messages.

## 11. Security

- Every endpoint must require authentication.
- Every activity must belong to a valid athlete.
- Athlete ownership must be derived from authenticated identity.
- Client-supplied AthleteId must not be trusted.
- Activities must be private by default.
- Other athletes' activities must not be accessible.
- Inaccessible activity IDs should return 404.
- Access tokens must never appear in application logs.
- Application logs must avoid unnecessary private athlete information.
- State-changing endpoints must support reasonable rate limiting.

## 12. Testing

### Unit Tests

Validate:

- Activity creation.
- Pause.
- Resume.
- Finish.
- Discard.
- Invalid transitions.
- Terminal state protection.
- Timing calculations.
- Pause intervals.
- Chronological validation.
- Domain invariants.

### Application Tests

Validate:

- Identity-to-athlete resolution.
- Ownership.
- Command validation.
- Operation ordering.
- Idempotency.
- Duplicate operation detection.
- Conflict handling.
- History query behavior.

### Integration Tests

Use PostgreSQL Testcontainers.

Validate:

- Activity persistence.
- Pause/resume persistence.
- Finish persistence.
- Discard persistence.
- Optimistic concurrency.
- Active activity uniqueness.
- Idempotent retries.
- Concurrent activity creation.
- Offline event ordering.
- Activity ownership.
- Pagination.
- JWT authorization.
- Problem Details responses.
- EF Core migrations.

### Architecture Tests

Validate the existing Clean Architecture dependency rules.

Domain must not depend on Infrastructure.

Application must not depend on Infrastructure or Presentation.

Infrastructure must not depend on Presentation.

Endpoints must not access DbContext directly.

## 13. Non-Functional Requirements

### Reliability

Lifecycle operations must be atomic and consistent.

### Offline Compatibility

Delayed mobile requests must be processed safely.

### Maintainability

Business rules must remain in the Domain layer.

### Performance

History queries must be indexed and paginated.

### Security

All activity resources must enforce athlete ownership.

### Observability

Use existing structured logging and OpenTelemetry instrumentation.

### Compatibility

SPEC-001, SPEC-002, and SPEC-003 must remain functional.

## 14. Acceptance Criteria

The implementation is accepted when:

1. Authenticated athletes can start running activities.
2. Activities have correct ownership.
3. Pause and resume operations work.
4. Finish transitions activities to Processing.
5. Discard transitions activities to Discarded.
6. Invalid state transitions are rejected.
7. Time calculations remain consistent.
8. Duplicate requests do not duplicate transitions.
9. Offline event timestamps are preserved.
10. Out-of-order requests produce predictable conflicts.
11. At most one activity is InProgress or Paused per athlete.
12. Processing activities do not block new activity creation.
13. Activity details are private.
14. History supports pagination.
15. PostgreSQL persistence functions correctly.
16. All applicable errors use Problem Details.
17. Unit tests pass.
18. Integration tests pass.
19. Architecture tests pass.
20. Existing functionality remains operational.

## 15. Definition of Done

SPEC-004 is complete when:

- The RunningActivity aggregate is implemented.
- Lifecycle transitions are functional.
- Activity timing is correctly managed.
- Offline-compatible operation identifiers are supported.
- Idempotency is durable.
- Concurrency is enforced.
- Athlete ownership is protected.
- History and detail endpoints work.
- PostgreSQL migrations are included.
- Error handling follows the existing centralized contract.
- Unit, integration, and architecture tests pass.
- OpenAPI is updated.
- No GPS or route-processing functionality is introduced.

The implementation must extend the existing PACE backend.

Do not recreate the Clean Architecture solution, authentication infrastructure, Athlete module, or global Problem Details middleware.