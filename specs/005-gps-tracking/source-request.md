# SPEC-005 — GPS Tracking & Offline Synchronization

**Project:** PACE — I'm Talking About Running  
**Feature ID:** 005-gps-tracking  
**Priority:** Critical  
**Status:** Proposed  
**Architecture:** Clean Architecture + DDD + CQRS  
**Framework:** .NET 10  
**Database:** PostgreSQL + PostGIS  
**Persistence:** Entity Framework Core + Npgsql  
**API:** ASP.NET Core Minimal APIs  
**Error Contract:** RFC 7807-compatible Problem Details  
**Dependencies:** SPEC-001, SPEC-002, SPEC-003, SPEC-004

---

# 1. Objective

Implement GPS Tracking and Offline Synchronization capabilities for the PACE backend.

The system must receive, validate, persist, and retrieve GPS coordinates associated with running activities.

The architecture must support mobile clients that record running activities without continuous internet connectivity and synchronize their GPS data when connectivity becomes available.

GPS points must be transmitted in batches to reduce network overhead and support reliable retries.

The system must provide durable idempotency, coordinate ordering, synchronization progress, route upload completion, and athlete ownership enforcement.

The implementation must preserve all existing Clean Architecture principles and reuse previously implemented infrastructure.

Distance calculation, pace calculation, calories, route analytics, and activity completion processing are outside this specification.

# 2. Business Context

PACE allows athletes to record running activities using a Flutter mobile application.

During a run, Flutter collects GPS coordinates using device location capabilities.

GPS samples are recorded locally regardless of network availability.

When network connectivity is available, Flutter synchronizes collected GPS data with the PACE backend.

The backend must handle:

- Intermittent network connectivity.
- Delayed uploads.
- Duplicate requests.
- Out-of-order batches.
- Incomplete uploads.
- Invalid coordinates.
- GPS measurements with low accuracy.
- Client application restarts.
- Server interruptions.
- Multiple device scenarios.
- Large running routes.

The system must not rely on continuous GPS streaming or uninterrupted mobile connectivity.

The mobile application remains responsible for GPS acquisition and local persistence.

The backend is responsible for durable ingestion, integrity validation, synchronization status, and secure retrieval.

# 3. Scope

## 3.1 Included

Implement:

1. GPS point domain model.
2. GPS batch ingestion.
3. Geographic coordinate validation.
4. Timestamp validation.
5. GPS metadata validation.
6. PostgreSQL geospatial persistence.
7. PostGIS integration.
8. Client-generated batch identifiers.
9. Sequence-based GPS point ordering.
10. Durable batch idempotency.
11. Duplicate GPS point prevention.
12. Out-of-order batch support.
13. Atomic batch persistence.
14. Synchronization progress tracking.
15. Missing GPS point sequence detection.
16. Explicit route upload completion.
17. Route upload integrity verification.
18. GPS point retrieval.
19. Cursor-based pagination for large routes.
20. Authentication and authorization.
21. Activity ownership verification.
22. Activity lifecycle integration.
23. FluentValidation.
24. Centralized Problem Details integration.
25. Structured logging and tracing.
26. EF Core mappings and migrations.
27. Unit tests.
28. Integration tests.
29. Architecture tests.
30. OpenAPI documentation.

## 3.2 Excluded

Do not implement:

- GPS acquisition on the mobile device.
- Flutter implementation.
- SQLite implementation on Flutter.
- Distance calculation.
- Average pace calculation.
- Moving speed analytics.
- Calories calculation.
- Elevation gain calculations.
- GPS route simplification.
- Map matching.
- Route visualization.
- Heatmaps.
- Route recommendations.
- Running statistics.
- Leaderboards.
- Social sharing.
- Background location services.
- WebSockets.
- SignalR.
- Kafka.
- RabbitMQ.
- Redis.
- Microservices.
- A complete route-processing worker.

These capabilities belong to future specifications.

# 4. Architectural Requirements

## AR-001: Clean Architecture

The implementation must use the existing projects:

- Pace.Domain
- Pace.Application
- Pace.Infrastructure
- Pace.Api

Do not recreate the solution.

Do not create additional production projects without an approved architectural decision.

## AR-002: Domain

Pace.Domain must contain the GPS tracking business model and its invariants.

Relevant domain concepts may include:

- TrackPoint.
- TrackBatch.
- GeoCoordinate.
- TrackUploadSession.
- TrackUploadStatus.

The final aggregate boundaries must be determined during technical planning.

Domain must not depend on:

- Entity Framework Core.
- PostgreSQL.
- PostGIS.
- ASP.NET Core.
- HTTP.
- JWT.
- External GPS SDKs.

## AR-003: Application

Pace.Application must contain:

- UploadTrackBatchCommand.
- GetTrackSynchronizationStatusQuery.
- CompleteTrackUploadCommand.
- GetActivityTrackQuery.
- Associated handlers.
- Validators.
- Application DTOs.
- Persistence abstractions.
- Activity integration contracts.

Application must not access DbContext directly.

## AR-004: Infrastructure

Pace.Infrastructure must implement:

- GPS point persistence.
- GPS batch persistence.
- Synchronization state persistence.
- PostGIS mappings.
- EF Core configurations.
- Database migrations.
- Concurrency control.
- Transaction management.

Infrastructure must not contain HTTP-specific business logic.

## AR-005: Presentation

Pace.Api must expose versioned Minimal API endpoints.

Endpoints must:

- Require authentication.
- Validate authorization.
- Accept request contracts.
- Invoke application use cases.
- Return explicit response contracts.
- Delegate applicable errors to the existing Problem Details infrastructure.

Do not implement GPS business logic inside endpoints.

## AR-006: Separation from Activities

Tracking and Activities must maintain explicit responsibilities.

Activities owns:

- Activity identity.
- Athlete ownership.
- Activity lifecycle.
- Start and finish timestamps.

Tracking owns:

- GPS point ingestion.
- GPS point ordering.
- GPS batches.
- GPS persistence.
- Track upload synchronization.
- Track upload completion.

Tracking must not directly modify Activity state.

Tracking must not query private Activities persistence implementations across module boundaries.

Use an approved application-level interface or internal contract to verify activity eligibility and ownership.

Do not add GPS point collections to the RunningActivity aggregate.

# 5. GPS Domain Model

## DR-001: TrackPoint

A TrackPoint represents one geographical observation recorded by the mobile device.

Required attributes:

| Attribute | Type | Required |
|---|---|---|
| ActivityId | Guid | Yes |
| SequenceNumber | Long | Yes |
| Latitude | Double | Yes |
| Longitude | Double | Yes |
| AltitudeMeters | Double? | No |
| AccuracyMeters | Double? | No |
| SpeedMetersPerSecond | Double? | No |
| HeadingDegrees | Double? | No |
| RecordedAtUtc | DateTime | Yes |

TrackPoint must be immutable after successful ingestion for the MVP.

TrackPoint must not contain calculated distance, pace, calories, or route analytics.

## DR-002: Geographic Coordinates

Coordinates must use the WGS84 geographic coordinate system.

Required validation:

- Latitude between -90 and 90.
- Longitude between -180 and 180.
- Numeric values must be finite.
- NaN and Infinity must be rejected.

The system must preserve coordinate precision without introducing unnecessary rounding.

Coordinate validation must be independent of infrastructure.

## DR-003: GPS Accuracy

AccuracyMeters represents the reported horizontal accuracy of the GPS measurement.

Rules:

- Optional.
- Must be finite.
- Must be greater than or equal to zero.
- Must not be interpreted as a guarantee of accuracy.

Poor-accuracy samples may be stored and classified for later processing.

The system must not discard every low-accuracy point automatically.

## DR-004: Altitude

AltitudeMeters must be optional.

When provided, it must be finite.

Altitude must not be used for elevation-gain calculations in this specification.

## DR-005: Speed

SpeedMetersPerSecond must be optional.

When provided, it must be finite and non-negative.

Reported speed must not be accepted as authoritative for future running metrics.

## DR-006: Heading

HeadingDegrees must be optional.

When provided, it must be within the range [0, 360).

Heading represents the reported direction of movement.

## DR-007: Point Ordering

Each GPS point must have a sequence number unique within its activity.

Sequence numbering starts at 1.

The sequence number must represent the original order of GPS acquisition.

Points from different batches may have interleaved sequence ranges when necessary.

The backend must not infer acquisition order from HTTP arrival order.

## DR-008: Point Timestamp

RecordedAtUtc must represent the time the GPS observation was recorded on the mobile device.

It must not be replaced by server ingestion time.

The backend must separately track ingestion timestamps where necessary.

GPS timestamps must be validated for chronological consistency.

A point must not be silently reordered based on its timestamp.

## DR-009: Activity Time Boundaries

GPS observations must belong to the logical period of the associated running activity.

The ingestion policy must validate samples against the activity's start and finish timestamps.

Reasonable clock tolerance must be documented during technical planning.

Invalid or contradictory timestamps must be rejected or explicitly classified according to a consistent policy.

GPS points received while an activity was paused must not automatically be interpreted as moving-time evidence.

Tracking must not independently recalculate lifecycle timing.

## DR-010: TrackBatch

A TrackBatch represents one submission of GPS points from the mobile client.

Suggested attributes:

- BatchId.
- ActivityId.
- PointCount.
- FirstSequenceNumber.
- LastSequenceNumber.
- PayloadHash.
- ReceivedAtUtc.
- ProcessingStatus.

The batch must retain enough metadata to support safe retries.

Batch identifiers must be generated by the client.

## DR-011: Track Upload State

A track upload must have an independent synchronization lifecycle.

Supported states:

- Receiving.
- Completed.

Receiving indicates that the backend may accept additional batches.

Completed indicates that the upload manifest has been validated and the route upload has been finalized.

Tracking upload status must not be confused with RunningActivity status.

## DR-012: Track Aggregate Boundaries

The design must avoid loading an entire running route into memory as one domain aggregate.

GPS points must be stored and retrieved efficiently without requiring all samples to be materialized for routine writes.

Use narrow transactional consistency boundaries for batch ingestion.

# 6. Batch GPS Ingestion

## BI-001: Batch Endpoint

Implement:

POST /api/v1/activities/{activityId}/track-points/batches

The endpoint must accept a batch of GPS points.

## BI-002: Batch Size

The system must accept batches containing between 1 and 100 GPS points.

A batch containing zero points must be rejected.

The maximum batch size must be configurable within documented server limits.

The API must enforce a bounded request body size.

## BI-003: Batch Identifier

Each request must contain a BatchId generated by Flutter.

BatchId must be stable across retries.

A new batch must use a new BatchId.

## BI-004: Atomic Persistence

Batch insertion must be atomic.

The system must not acknowledge a partially persisted batch as successful.

If a batch contains invalid data, the full batch must be rejected.

A batch acknowledgement must occur only after its transaction is committed.

## BI-005: Batch Idempotency

The backend must store durable batch identity and canonical payload information.

Exact retries must return the previously accepted result without inserting GPS points again.

Reusing the same BatchId with different payload content must return a conflict.

Idempotency must survive application restarts.

## BI-006: Duplicate Point Prevention

The combination of ActivityId and SequenceNumber must be unique.

A duplicate point must not be inserted twice.

If an already stored sequence number is submitted with conflicting point content, the batch must be rejected.

The system must not silently overwrite previously accepted GPS observations.

## BI-007: Out-of-Order Batches

The backend must accept batches in any arrival order while the upload is Receiving.

For example:

- Batch 3 arrives first.
- Batch 1 arrives second.
- Batch 2 arrives last.

All batches may be accepted if their points are valid and do not conflict.

A missing earlier batch must not prevent accepting a later batch.

Final upload completion must verify sequence continuity.

## BI-008: Partial Network Failures

When the client loses connectivity after sending a batch, it may safely retry using the same BatchId.

The server must return a consistent acknowledgement for accepted retries.

## BI-009: Validation

Validate:

- Activity identifier.
- Batch identifier.
- Batch size.
- Unique point sequences inside the batch.
- Coordinate ranges.
- Finite numeric values.
- Timestamps.
- Numeric metadata.
- Upload status.
- Activity ownership.
- Activity lifecycle eligibility.

Validation must not attempt to calculate final distance or pace.

## BI-010: Transaction Boundaries

Batch metadata and GPS points must be persisted within a consistent transaction.

A failure must not leave a successfully acknowledged batch without its corresponding points.

Use database constraints as the final guard against concurrent duplicate submissions.

# 7. Activity Lifecycle Integration

## AL-001: Eligible Activity States

The backend must allow GPS batch ingestion when the associated activity is:

- InProgress.
- Paused.
- Processing.

The backend must reject ingestion when an activity is:

- Completed.
- Discarded.

A Completed activity must not accept additional GPS points.

## AL-002: Offline Finalization

An athlete may finish a run while offline.

Flutter may later synchronize:

1. The activity lifecycle.
2. The GPS point batches.
3. The final track upload manifest.

Therefore, an activity in Processing must continue accepting valid GPS batches until its track upload is completed.

## AL-003: Activity Ownership

The backend must verify that the current authenticated athlete owns the activity.

The client must not submit or override AthleteId.

## AL-004: Activity Not Found

Unknown or inaccessible activities must return HTTP 404.

The API must not reveal whether an inaccessible activity belongs to another athlete.

## AL-005: Concurrent State Changes

The technical plan must define how batch ingestion and changes to activity eligibility are coordinated safely.

The implementation must revalidate eligibility when committing relevant writes.

A batch must not be accepted based only on a stale activity status observed before a concurrent terminal transition.

## AL-006: Processing State

Tracking must not change a RunningActivity from Processing to Completed.

The completion of GPS synchronization and the completion of activity processing are separate operations.

SPEC-006 will be responsible for processing GPS data and completing eligible activities.

# 8. Offline Synchronization

## OS-001: Offline-First Design

The API must support delayed GPS synchronization.

The backend must not assume that GPS samples are uploaded immediately after acquisition.

## OS-002: Persistent Client Data

The synchronization contract must allow Flutter to retain local GPS data until the backend acknowledges successful persistence.

Flutter implementation is outside this specification.

## OS-003: Synchronization Status

Implement:

GET /api/v1/activities/{activityId}/track/sync-status

The endpoint must report:

- ActivityId.
- UploadStatus.
- ReceivedPointCount.
- HighestReceivedSequence.
- MissingSequenceRanges when determinable.
- LastReceivedAtUtc.
- CompletedAtUtc, nullable.

Missing sequence ranges must be bounded to avoid unbounded responses.

## OS-004: Missing Sequences

The system must detect missing sequence numbers between the first expected sequence and the highest received sequence.

For example:

Received sequences:

1, 2, 3, 7, 8, 9.

Missing sequences:

4, 5, 6.

The status response should help the mobile client identify which observations need to be retransmitted.

The server must not assume the route ends at the highest sequence until the upload manifest is submitted.

## OS-005: Explicit Upload Completion

Implement:

POST /api/v1/activities/{activityId}/track/complete

The client must declare that it has finished sending GPS observations.

## OS-006: Completion Manifest

Completion must include:

- CompletionOperationId.
- ExpectedPointCount.
- LastSequenceNumber.

The final route must contain exactly the expected number of points.

For a non-empty track, sequence numbers must be continuous from 1 through LastSequenceNumber.

ExpectedPointCount must equal LastSequenceNumber for a continuously numbered route.

## OS-007: Empty Tracks

An activity may contain zero GPS points due to denied location permissions, unavailable GPS hardware, or other legitimate conditions.

An empty upload must be explicitly declared with:

- ExpectedPointCount = 0.
- LastSequenceNumber = 0.

Empty routes must not produce fabricated GPS observations.

A zero-point upload may be completed successfully if the activity is otherwise eligible.

SPEC-006 must define how it processes an activity without GPS data.

## OS-008: Completion Validation

Before marking the upload Completed, verify:

1. The activity belongs to the authenticated athlete.
2. The activity is in Processing.
3. All submitted batches are committed.
4. The manifest is valid.
5. The point count matches.
6. Required sequence numbers are present.
7. No conflicting observations exist.
8. The upload has not already been completed with a different manifest.

If points are missing, completion must fail with an explicit recoverable error.

## OS-009: Idempotent Completion

Exact retries of the same completion request must succeed without creating duplicate effects.

A different manifest submitted after completion must be rejected with a conflict.

## OS-010: Upload Immutability

Once a track upload is Completed, further point insertions must be rejected.

The completed track must provide a stable dataset for future route processing.

## OS-011: Reconciliation

The mobile client must be able to:

1. Query synchronization status.
2. Determine whether additional points are missing.
3. Retransmit missing batches or points using valid stable identifiers.
4. Retry completion.
5. Confirm successful route upload.

The backend must not require the client to resend the entire route when only a subset is missing.

# 9. Application Use Cases

## UC-001: UploadTrackBatch

**Actor:** Authenticated athlete.

### Preconditions

- Valid JWT.
- Active identity.
- Athlete profile exists.
- Athlete owns the activity.
- Activity is eligible for ingestion.
- Track upload is Receiving.

### Process

1. Resolve authenticated athlete.
2. Verify activity ownership.
3. Verify activity status.
4. Validate batch metadata.
5. Validate all GPS points.
6. Check durable batch idempotency.
7. Detect conflicting point sequences.
8. Persist batch and points atomically.
9. Return a durable acknowledgement.

### Expected Result

All batch points are persisted or the complete batch is rejected.

## UC-002: GetTrackSynchronizationStatus

**Actor:** Authenticated activity owner.

### Process

1. Authenticate.
2. Resolve athlete ownership.
3. Retrieve upload state.
4. Calculate bounded missing sequence ranges.
5. Return synchronization progress.

### Expected Result

The client receives sufficient information to reconcile local and remote GPS observations.

## UC-003: CompleteTrackUpload

**Actor:** Authenticated activity owner.

### Process

1. Authenticate.
2. Verify ownership.
3. Verify activity is Processing.
4. Validate completion operation identity.
5. Validate expected point count.
6. Verify sequence continuity.
7. Verify no conflicting observations.
8. Mark track upload Completed.
9. Persist completion metadata.
10. Return final upload summary.

### Expected Result

The route upload is immutable and ready for processing.

## UC-004: GetActivityTrack

**Actor:** Authenticated activity owner.

### Process

1. Authenticate.
2. Verify ownership.
3. Validate pagination.
4. Retrieve GPS points ordered by SequenceNumber.
5. Return the requested page.

### Expected Result

GPS points are returned in their original acquisition order.

# 10. REST API Contracts

All endpoints must use the existing `/api/v1` prefix.

## API-001: Upload GPS Batch

**POST /api/v1/activities/{activityId}/track-points/batches**

### Request

```json
{
  "batchId": "a4f38977-b816-48ba-b88f-53474490d095",
  "points": [
    {
      "sequenceNumber": 1,
      "latitude": 19.432608,
      "longitude": -99.133209,
      "altitudeMeters": 2240.5,
      "accuracyMeters": 4.2,
      "speedMetersPerSecond": 2.8,
      "headingDegrees": 90.0,
      "recordedAtUtc": "2026-11-30T12:00:00Z"
    },
    {
      "sequenceNumber": 2,
      "latitude": 19.432708,
      "longitude": -99.133309,
      "altitudeMeters": 2240.8,
      "accuracyMeters": 4.1,
      "speedMetersPerSecond": 2.9,
      "headingDegrees": 92.0,
      "recordedAtUtc": "2026-11-30T12:00:05Z"
    }
  ]
}
```

### Response

HTTP 200 OK.

```json
{
  "activityId": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "batchId": "a4f38977-b816-48ba-b88f-53474490d095",
  "acceptedPointCount": 2,
  "status": "Accepted",
  "alreadyProcessed": false
}
```

An exact retry must return the same accepted batch identity and point count.

The response may set alreadyProcessed to true for a replayed acknowledgement.

No duplicate points may be inserted.

## API-002: Get Synchronization Status

**GET /api/v1/activities/{activityId}/track/sync-status**

### Response

HTTP 200 OK.

```json
{
  "activityId": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "uploadStatus": "Receiving",
  "receivedPointCount": 7,
  "highestReceivedSequence": 10,
  "missingSequenceRanges": [
    {
      "from": 4,
      "to": 6
    }
  ],
  "missingRangesTruncated": false,
  "lastReceivedAtUtc": "2026-11-30T12:45:10Z",
  "completedAtUtc": null
}
```

The API must clearly distinguish an unknown final route length from a verified completed route.

## API-003: Complete Track Upload

**POST /api/v1/activities/{activityId}/track/complete**

### Request

```json
{
  "completionOperationId": "d2a546a2-9829-45a5-bbdc-920b0ad04568",
  "expectedPointCount": 720,
  "lastSequenceNumber": 720
}
```

### Success Response

HTTP 200 OK.

```json
{
  "activityId": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "uploadStatus": "Completed",
  "receivedPointCount": 720,
  "completedAtUtc": "2026-11-30T13:05:00Z"
}
```

The endpoint must be idempotent.

Completion must fail when required GPS points are missing.

## API-004: Get Activity GPS Track

**GET /api/v1/activities/{activityId}/track-points?limit=100&cursor=...**

### Response

HTTP 200 OK.

```json
{
  "activityId": "54eaa792-a89d-4468-b518-b760a9ab21d2",
  "items": [
    {
      "sequenceNumber": 1,
      "latitude": 19.432608,
      "longitude": -99.133209,
      "altitudeMeters": 2240.5,
      "accuracyMeters": 4.2,
      "speedMetersPerSecond": 2.8,
      "headingDegrees": 90.0,
      "recordedAtUtc": "2026-11-30T12:00:00Z"
    }
  ],
  "nextCursor": null,
  "hasMore": false
}
```

Requirements:

- Default limit: 100.
- Maximum limit: 500.
- Ordering by SequenceNumber ascending.
- Cursor-based pagination.
- Strict ownership authorization.
- No unbounded route loading.

The response must not calculate GPS-derived performance metrics.

# 11. PostgreSQL + PostGIS Persistence

## DB-001: Database Schema

Use the logical schema:

`tracking`

## DB-002: Track Points

Suggested table:

`tracking.track_points`

Suggested columns:

- activity_id UUID NOT NULL.
- sequence_number BIGINT NOT NULL.
- location GEOGRAPHY(Point,4326) NOT NULL.
- altitude_meters DOUBLE PRECISION NULL.
- accuracy_meters DOUBLE PRECISION NULL.
- speed_meters_per_second DOUBLE PRECISION NULL.
- heading_degrees DOUBLE PRECISION NULL.
- recorded_at_utc TIMESTAMPTZ NOT NULL.
- received_at_utc TIMESTAMPTZ NOT NULL.
- batch_id UUID NOT NULL.

Primary key:

(activity_id, sequence_number).

The coordinate mapping must preserve longitude/latitude ordering correctly.

## DB-003: Track Batches

Suggested table:

`tracking.track_batches`

Fields:

- batch_id UUID.
- activity_id UUID.
- payload_hash VARCHAR.
- point_count INTEGER.
- first_sequence_number BIGINT.
- last_sequence_number BIGINT.
- received_at_utc TIMESTAMPTZ.
- status VARCHAR.

Use a unique constraint for ActivityId and BatchId.

## DB-004: Upload State

Suggested table:

`tracking.track_uploads`

Fields:

- activity_id UUID PRIMARY KEY.
- status VARCHAR.
- received_point_count BIGINT.
- highest_received_sequence BIGINT.
- completed_at_utc TIMESTAMPTZ NULL.
- completion_operation_id UUID NULL.
- completion_manifest_hash VARCHAR NULL.
- version UUID.

Track upload records may be created lazily upon first successful batch or explicit empty-track completion.

The design must define how an activity with no existing upload record is represented in synchronization status responses.

## DB-005: Geospatial Mapping

Use Npgsql and NetTopologySuite with PostGIS.

Coordinates must use SRID 4326.

Use an appropriate Point mapping.

Ensure longitude maps to the X coordinate and latitude to the Y coordinate.

## DB-006: Indexes

Required indexes:

- Track points by ActivityId and SequenceNumber.
- Track batches by ActivityId and BatchId.
- Track uploads by ActivityId.

A spatial GiST index should only be introduced when geospatial query requirements justify it.

The primary GPS retrieval pattern in this specification is ordered lookup by ActivityId, not geographic proximity search.

## DB-007: Transactions

Batch metadata and point insertion must be transactional.

Track completion must be atomic.

Concurrent batch ingestion and completion must not result in a Completed upload with unverified or subsequently inserted points.

The implementation must use a documented locking or concurrency strategy.

## DB-008: Migrations

Generate version-controlled EF Core migrations.

Do not reset existing databases.

Do not modify unrelated Identity, Athletes, or Activities schema definitions without an approved reason.

## DB-009: Performance

The implementation must avoid loading all route points into memory for routine ingestion and paginated retrieval.

Database access must use asynchronous operations.

Large batches must be bounded.

Do not introduce distributed storage or partitioning before performance measurements justify them.

# 12. Authorization and Privacy

## SEC-001: Authentication

Every Tracking endpoint must require a valid JWT.

## SEC-002: Active Identity

The authenticated identity must be Active.

## SEC-003: Athlete Ownership

The authenticated athlete must own the requested activity.

## SEC-004: Private Routes

All GPS tracks must be private by default.

## SEC-005: No Client-Supplied Ownership

The API must not trust a client-provided AthleteId.

## SEC-006: Logging

Do not log complete GPS request bodies.

Do not log full coordinate arrays.

Avoid logging precise GPS locations in application logs and traces.

## SEC-007: Sensitive Data

GPS coordinates must be treated as sensitive personal data.

Access must be restricted through authorization.

## SEC-008: Future Sharing

Public route sharing must be implemented through a separate specification with privacy safeguards.

## SEC-009: Transport Security

Production endpoints must use HTTPS.

## SEC-010: Abuse Prevention

Implement configurable rate limits and request size limits.

Legitimate offline synchronization must remain supported.

# 13. Centralized Error Handling

Reuse the existing global exception-handling implementation from SPEC-002.

Do not introduce a separate Tracking exception middleware.

All applicable errors must use RFC 7807-compatible Problem Details.

Required properties:

- type.
- title.
- status.
- detail.
- instance.

Required extensions:

- errorCode.
- traceId.

## Error Catalog

| Condition | HTTP | Error Code |
|---|---|---|
| Missing authentication | 401 | UNAUTHORIZED |
| Forbidden identity | 403 | FORBIDDEN |
| Activity not found/inaccessible | 404 | ACTIVITY_NOT_FOUND |
| Invalid coordinates | 422 | INVALID_GPS_COORDINATES |
| Invalid GPS timestamp | 422 | INVALID_GPS_TIMESTAMP |
| Invalid batch content | 422 | INVALID_TRACK_BATCH |
| Batch exceeds size limit | 413 | TRACK_BATCH_TOO_LARGE |
| Duplicate batch with different payload | 409 | TRACK_BATCH_CONFLICT |
| Existing point sequence conflict | 409 | TRACK_POINT_CONFLICT |
| Upload already completed | 409 | TRACK_UPLOAD_ALREADY_COMPLETED |
| Missing GPS points on completion | 409 | TRACK_INCOMPLETE |
| Activity in invalid state | 409 | INVALID_ACTIVITY_STATE |
| Concurrent upload conflict | 409 | TRACK_CONCURRENCY_CONFLICT |
| Rate limit exceeded | 429 | RATE_LIMIT_EXCEEDED |
| Database temporarily unavailable | 503 | SERVICE_UNAVAILABLE |
| Unexpected failure | 500 | INTERNAL_SERVER_ERROR |

Malformed request syntax must return HTTP 400.

The API must not expose raw database exceptions.

Expected conflicts must use the existing application result/error taxonomy.

## Example Problem Details

```json
{
  "type": "https://api.pace.app/problems/track-incomplete",
  "title": "Track Upload Incomplete",
  "status": 409,
  "detail": "The track upload cannot be completed because GPS points are missing.",
  "instance": "/api/v1/activities/54eaa792-a89d-4468-b518-b760a9ab21d2/track/complete",
  "errorCode": "TRACK_INCOMPLETE",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "missingSequenceRanges": [
    {
      "from": 101,
      "to": 120
    }
  ]
}
```

Missing sequence information must be bounded.

The implementation must not reveal private GPS data through error messages.

# 14. Observability

Use the existing OpenTelemetry infrastructure.

Introduce appropriate metrics for:

- GPS batches received.
- GPS points accepted.
- GPS batches rejected.
- Duplicate batch retries.
- Batch ingestion latency.
- Incomplete uploads.
- Completed uploads.
- GPS synchronization errors.

Use structured logs for operational failures.

Telemetry must not contain raw GPS coordinates.

Use the existing trace correlation strategy.

# 15. User Stories

## US-001: Upload GPS Points

As an authenticated athlete, I want to upload recorded GPS points so that my running route is saved on the server.

Acceptance criteria:

1. The upload endpoint accepts valid batches.
2. All points are persisted atomically.
3. The API returns a durable acknowledgement.
4. Invalid batches are rejected.
5. Activity ownership is enforced.

## US-002: Synchronize After Losing Internet

As an athlete, I want my GPS route to synchronize after connectivity returns.

Acceptance criteria:

1. Delayed batches are accepted.
2. Out-of-order batches are accepted.
3. Exact retries do not duplicate data.
4. Synchronization status can be queried.
5. Missing points can be identified.

## US-003: Prevent Duplicate GPS Data

As an athlete, I want repeated uploads to be safe.

Acceptance criteria:

1. BatchId is used for idempotency.
2. Exact retries are accepted without duplicate insertion.
3. Conflicting retries are rejected.
4. Point sequence uniqueness is enforced.

## US-004: Complete GPS Synchronization

As an athlete, I want to confirm that all my GPS observations have reached the backend.

Acceptance criteria:

1. Completion requires an explicit manifest.
2. Missing points prevent completion.
3. Valid completed uploads become immutable.
4. Completion retries are idempotent.
5. The backend returns the verified point count.

## US-005: Retrieve My GPS Route

As an athlete, I want to retrieve my recorded GPS points so that the mobile application can reconstruct my route.

Acceptance criteria:

1. Authentication is required.
2. Ownership is verified.
3. Points are returned in sequence order.
4. Pagination is supported.
5. Other athletes' tracks are inaccessible.

## US-006: Protect My Location Privacy

As an athlete, I want my exact GPS route to remain private.

Acceptance criteria:

1. GPS data is private by default.
2. Other users cannot retrieve my coordinates.
3. Routes are not exposed through public APIs.
4. Raw coordinates are not written to diagnostic logs.

# 16. Edge Cases

The implementation must explicitly handle:

1. Empty batch.
2. Oversized batch.
3. Invalid latitude.
4. Invalid longitude.
5. NaN or Infinity values.
6. Duplicate point sequences within one batch.
7. Duplicate sequences across batches.
8. Same BatchId with identical content.
9. Same BatchId with different content.
10. Batch 3 arriving before batch 1.
11. Missing initial sequence.
12. Missing intermediate sequences.
13. GPS timestamps out of chronological order.
14. GPS points outside the activity time range.
15. Suspicious client clock differences.
16. Points recorded while the activity was paused.
17. Activity not found.
18. Activity owned by another user.
19. Activity in Processing.
20. Activity in Discarded.
21. Activity in Completed.
22. Upload already completed.
23. Completion with missing points.
24. Completion with incorrect expected count.
25. Completion with zero points.
26. Repeated completion.
27. Conflicting completion manifests.
28. Multiple simultaneous batch requests.
29. Batch arriving during completion.
30. Database connection failure.
31. API restart after batch persistence.
32. Lost HTTP response after successful commit.
33. Network interruption during upload.
34. Client retry after an unknown outcome.
35. Request cancellation.
36. Invalid pagination cursor.
37. Very large route history.
38. Invalid GPS metadata.
39. Rate limit exceeded.
40. Malformed request body.

Each relevant scenario must have an explicit expected outcome and automated test coverage.

# 17. Testing Requirements

## 17.1 Domain Unit Tests

Validate:

- Geographic coordinate validation.
- GPS metadata validation.
- Point sequence rules.
- Batch invariants.
- Upload status transitions.
- Completion manifest invariants.
- Empty-track completion.
- Timestamp consistency rules.

## 17.2 Application Unit Tests

Validate:

- Activity ownership resolution.
- Activity eligibility.
- Batch validation.
- Idempotency.
- Duplicate detection.
- Out-of-order batch handling.
- Missing sequence detection.
- Upload completion.
- Upload immutability.
- Application error categorization.

## 17.3 Integration Tests

Use PostgreSQL Testcontainers with PostGIS enabled.

Verify:

1. PostGIS extension availability.
2. Point geometry persistence.
3. Correct longitude/latitude mapping.
4. Batch persistence.
5. Batch atomicity.
6. Exact duplicate retry behavior.
7. Conflicting batch rejection.
8. Unique point sequence enforcement.
9. Out-of-order batch ingestion.
10. Synchronization status.
11. Missing sequence detection.
12. Upload completion.
13. Empty-track completion.
14. Completion idempotency.
15. Concurrent batch insertion.
16. Concurrent completion and batch insertion.
17. Activity authorization.
18. Identity authorization.
19. Retrieval pagination.
20. Problem Details error contracts.
21. Database migrations.
22. Regression of existing features.

## 17.4 Architecture Tests

Verify:

- Domain does not reference Infrastructure.
- Application does not reference Infrastructure.
- Application does not reference Presentation.
- Infrastructure does not reference Presentation.
- Tracking does not directly modify Activities persistence.
- Endpoints do not use DbContext directly.
- Domain models do not include HTTP-specific types.
- Application handlers do not return ProblemDetails objects.

## 17.5 Offline Synchronization Integration Tests

Simulate:

- A complete GPS route uploaded after the activity has finished.
- Multiple batches received out of order.
- Network failure followed by retry.
- Application restart between uploads.
- Duplicate batch submissions.
- Missing GPS ranges.
- Recovery of missing GPS observations.
- Successful upload completion after reconciliation.

The tests must prove that no observations are silently lost or duplicated in acknowledged uploads.

# 18. Non-Functional Requirements

## NFR-001: Reliability

Batch persistence must be transactional.

Acknowledged batches must survive application restart.

## NFR-002: Offline Compatibility

The backend must support delayed and retryable GPS synchronization.

## NFR-003: Performance

GPS ingestion must avoid per-point HTTP requests.

Database queries must be bounded and indexed.

## NFR-004: Scalability

The data model must support future growth in GPS point volume.

The MVP must not require premature database sharding or distributed messaging.

## NFR-005: Security

GPS coordinates must remain private and access-controlled.

## NFR-006: Maintainability

Tracking business rules must remain independent of infrastructure.

## NFR-007: Observability

Operational failures and synchronization progress must be diagnosable without exposing coordinates.

## NFR-008: Compatibility

SPEC-001, SPEC-002, SPEC-003, and SPEC-004 must remain functional.

## NFR-009: Extensibility

The completed track dataset must be suitable for subsequent route-processing functionality.

# 19. Prohibited Practices

The implementation MUST NOT:

1. Recreate the existing Clean Architecture solution.
2. Reimplement authentication.
3. Recreate the Activity aggregate.
4. Modify Activity lifecycle rules without justification.
5. Directly modify Activities tables from Tracking.
6. Store GPS points as an unstructured JSON array in the Activity entity.
7. Load all route points into memory for routine operations.
8. Send one HTTP request per GPS point.
9. Assume HTTP arrival order equals GPS acquisition order.
10. Acknowledge partially persisted batches.
11. Silently overwrite conflicting GPS points.
12. Accept additional points after completed upload.
13. Implement distance calculations.
14. Implement pace calculations.
15. Implement calories calculations.
16. Introduce Kafka or Redis.
17. Introduce microservices.
18. Implement a second exception middleware.
19. Expose raw SQL or infrastructure exceptions.
20. Log raw GPS routes.
21. Trust client-supplied AthleteId.
22. Generate placeholder tests.
23. Mark a RunningActivity as Completed from Tracking.
24. Claim that a route has been fully synchronized without validating the upload manifest.

# 20. Success Criteria

SC-001: Authenticated athletes can upload GPS batches.

SC-002: GPS points are persisted in PostgreSQL/PostGIS.

SC-003: WGS84 coordinates are stored correctly.

SC-004: Invalid coordinates are rejected.

SC-005: Exact batch retries do not duplicate points.

SC-006: Conflicting duplicate batches are rejected.

SC-007: Out-of-order batches are accepted safely.

SC-008: Missing sequences can be detected.

SC-009: Synchronization status is available.

SC-010: Final upload manifests are validated.

SC-011: Upload completion is idempotent.

SC-012: Completed uploads reject additional points.

SC-013: Processing activities accept delayed GPS uploads.

SC-014: Discarded and Completed activities reject GPS uploads.

SC-015: Activity ownership is enforced.

SC-016: GPS points can be retrieved in sequence order.

SC-017: Retrieval supports pagination.

SC-018: GPS data is private by default.

SC-019: All applicable errors use centralized Problem Details.

SC-020: Unit tests pass.

SC-021: Integration tests pass.

SC-022: Architecture tests pass.

SC-023: Database migrations work.

SC-024: The complete solution builds.

SC-025: Existing functionality remains operational.

SC-026: Completed track uploads are ready for SPEC-006 processing.

# 21. Definition of Done

SPEC-005 is complete when:

- The Tracking domain model is implemented.
- GPS batch ingestion works.
- PostgreSQL/PostGIS persistence works.
- Coordinates are stored correctly.
- GPS validation is enforced.
- Batch idempotency is durable.
- Duplicate observations are prevented.
- Out-of-order batches are supported.
- Synchronization status is available.
- Missing sequence ranges can be detected.
- Route upload completion works.
- Completed uploads are immutable.
- Activity lifecycle integration works.
- Athlete ownership is enforced.
- GPS retrieval endpoints work.
- Error handling uses the established Problem Details infrastructure.
- Structured logging and observability are implemented.
- EF Core migrations are included.
- Unit tests pass.
- Integration tests pass.
- Architecture tests pass.
- OpenAPI documentation is updated.
- Existing features remain functional.
- No GPS-derived athletic performance calculations are introduced.

The implementation must extend the existing PACE backend without recreating the foundation, authentication, athlete profile, running activities, or centralized exception-handling infrastructure.