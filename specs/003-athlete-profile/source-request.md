# SPEC-003: Athlete Profile Management

**Project:** PACE — I'm Talking About Running  
**Feature ID:** 003-athlete-profile  
**Priority:** High  
**Status:** Proposed  
**Architecture:** Clean Architecture + DDD + CQRS  
**Framework:** .NET 10  
**Database:** PostgreSQL  
**API:** ASP.NET Core Minimal APIs  
**Error Contract:** RFC 7807-compatible Problem Details  
**Dependencies:** SPEC-001 and SPEC-002

---

# 1. Objective

Implement the Athlete Profile Management module for PACE.

The module must allow authenticated users to create, retrieve, and update their personal running profiles.

The implementation must preserve the Clean Architecture principles established in the PACE Project Constitution.

The Athlete module must integrate with the existing Identity module without duplicating authentication responsibilities.

The module must expose secure and predictable REST APIs for future consumption by the Flutter mobile application.

All failures must be handled through the centralized error-handling infrastructure established in SPEC-002.

---

# 2. Business Context

PACE is a mobile-first running platform.

Each authenticated user requires a personal athlete profile containing basic information and running-related preferences.

The athlete profile will become the foundation for future features such as:

- Running activities.
- GPS tracking.
- Running statistics.
- Performance calculations.
- Running history.
- Challenges.
- Social features.

The first implementation must focus on personal profile management rather than social interactions.

Each internal PACE identity may own at most one athlete profile.

An internal identity may temporarily exist without an athlete profile.

---

# 3. Scope

## 3.1 Included

Implement:

1. Athlete domain model.
2. Athlete aggregate root.
3. Athlete profile creation.
4. Current athlete profile retrieval.
5. Athlete profile updates.
6. Username uniqueness.
7. Athlete preference management.
8. Optional physical measurements.
9. Identity-to-athlete association.
10. Owner-based authorization.
11. Domain validation.
12. Application validation with FluentValidation.
13. PostgreSQL persistence.
14. EF Core configurations.
15. Database migrations.
16. Optimistic concurrency control.
17. API contracts.
18. Error handling integration.
19. Unit tests.
20. Integration tests.
21. Architecture tests.
22. OpenAPI documentation.

## 3.2 Excluded

Do not implement:

- Running activities.
- GPS tracking.
- Route processing.
- Statistics calculations.
- User authentication.
- Password management.
- Athlete social relationships.
- Followers and following.
- Public profile search.
- Profile pictures and uploads.
- Athlete rankings.
- Training plans.
- Health device integrations.
- Body composition history.
- Weight history.
- Notifications.
- User account deletion workflows.
- Administrative profile management endpoints.

Future functionality must not be implemented prematurely.

---

# 4. Clean Architecture Requirements

## AR-001: Existing Project Structure

The feature must use the existing projects:

- Pace.Domain
- Pace.Application
- Pace.Infrastructure
- Pace.Api

Do not recreate the solution.

Do not introduce new production projects.

## AR-002: Domain Responsibilities

Pace.Domain must own:

- Athlete aggregate.
- Athlete business rules.
- Athlete value objects.
- Profile-related domain events when useful.
- Domain invariants.

The domain must not depend on:

- ASP.NET Core.
- Entity Framework Core.
- PostgreSQL.
- JWT.
- FluentValidation.
- HTTP status codes.
- Problem Details.

## AR-003: Application Responsibilities

Pace.Application must contain:

- CreateAthleteCommand.
- UpdateAthleteCommand.
- GetCurrentAthleteQuery.
- Associated handlers.
- Input validators.
- Response DTOs.
- Athlete persistence abstractions.
- Application error contracts.

Application must rely on the current-user abstraction created during SPEC-002.

Application must not read JWT claims directly.

## AR-004: Infrastructure Responsibilities

Pace.Infrastructure must implement:

- Athlete persistence.
- EF Core entity configurations.
- Database migrations.
- Username uniqueness enforcement.
- Optimistic concurrency support.
- Infrastructure dependency registration.

Infrastructure must not implement business decisions that belong in Domain.

## AR-005: Presentation Responsibilities

Pace.Api must expose Minimal API endpoints.

Endpoints must:

- Receive requests.
- Invoke application use cases.
- Map successful results to HTTP responses.
- Delegate errors to the centralized error handling infrastructure.

Endpoints must not contain business rules.

Endpoints must not access DbContext directly.

---

# 5. Domain Model

## DR-001: Athlete Aggregate Root

Create an Athlete aggregate root.

Required attributes:

| Attribute | Type | Required |
|---|---|---|
| Id | Guid | Yes |
| IdentityId | Guid | Yes |
| Username | String | Yes |
| DisplayName | String | Yes |
| HeightCm | Decimal? | No |
| WeightKg | Decimal? | No |
| PreferredDistanceUnit | Enum | Yes |
| CreatedAtUtc | DateTime | Yes |
| UpdatedAtUtc | DateTime | Yes |
| Version | Guid | Yes |

The athlete aggregate must protect its invariants.

The aggregate must not expose unrestricted public property setters.

State changes must be performed through explicit domain behavior.

## DR-002: Identity Association

Each Athlete must be associated with exactly one internal Identity.

The IdentityId must originate from the validated authenticated user context.

The client must not be allowed to specify an arbitrary IdentityId.

Only one athlete profile may exist per IdentityId.

Identity ownership must remain stable throughout the athlete profile lifecycle.

## DR-003: Username

Username must satisfy:

- Minimum length: 3 characters.
- Maximum length: 24 characters.
- Allowed characters: lowercase ASCII letters, digits, underscores, and periods.
- Must begin with a lowercase letter.
- Must not contain spaces.
- Must be unique case-insensitively.
- Leading and trailing whitespace must be rejected.
- Reserved usernames must not be accepted.

Suggested reserved values:

- admin
- administrator
- support
- pace
- system
- official
- root

The system must normalize usernames to lowercase.

Username validation must not rely exclusively on database constraints.

The database must enforce uniqueness independently.

## DR-004: Display Name

DisplayName must:

- Be required.
- Contain between 2 and 60 characters after trimming.
- Support Unicode characters, including accents.
- Reject blank or whitespace-only values.
- Be normalized according to documented whitespace rules.

DisplayName does not need to be unique.

## DR-005: Height

HeightCm must:

- Be optional.
- Use centimeters internally.
- Accept values from 80 to 250 when provided.
- Support reasonable decimal precision.
- Reject zero and negative values.

The specified range is an MVP data-quality rule and must be documented as configurable or revisable.

## DR-006: Weight

WeightKg must:

- Be optional.
- Use kilograms internally.
- Accept values from 20 to 350 when provided.
- Support reasonable decimal precision.
- Reject zero and negative values.

Weight must be treated as private personal information.

Weight history is outside this feature.

## DR-007: Preferred Distance Unit

The system must support:

- Kilometers.
- Miles.

Default value:

Kilometers.

The preference must affect future presentation of distance-related information.

The persistence model must not change physical distance storage units based on user preferences.

## DR-008: Profile Version

Each Athlete aggregate must contain a concurrency version.

The version must change whenever the athlete profile is successfully modified.

The version must support optimistic concurrency validation.

## DR-009: Domain Behavior

The Athlete aggregate should expose meaningful operations such as:

- CreateProfile.
- UpdateBasicInformation.
- UpdatePhysicalMeasurements.
- ChangeDistanceUnit.

Final method names may be adjusted during technical planning.

Domain methods must enforce relevant invariants.

## DR-010: Domain Events

Relevant domain events may include:

- AthleteCreated.
- AthleteProfileUpdated.

Domain events must be introduced only when there is a concrete consumer or documented reason.

Do not introduce distributed messaging for this feature.

---

# 6. Application Use Cases

## UC-001: CreateAthlete

**Actor:** Authenticated PACE user.

### Preconditions

- User has a valid JWT.
- Internal identity exists.
- Internal identity is Active.
- User does not already have an athlete profile.

### Input

- Username.
- DisplayName.
- HeightCm (optional).
- WeightKg (optional).
- PreferredDistanceUnit (optional).

### Process

1. Resolve the internal IdentityId from the authenticated context.
2. Verify that the identity is eligible to create a profile.
3. Validate input.
4. Verify username availability.
5. Verify that no athlete profile exists for the identity.
6. Create the Athlete aggregate.
7. Persist the athlete.
8. Return the created profile.

### Expected Result

A new athlete profile associated with the current identity.

### Error Scenarios

- Missing authentication: 401.
- Inactive identity: 403.
- Invalid input: 422.
- Existing athlete profile: 409.
- Username already registered: 409.
- Unexpected server error: 500.

Database unique constraints must also protect against concurrent creation requests.

## UC-002: GetCurrentAthlete

**Actor:** Authenticated PACE user.

### Preconditions

- Valid authentication.
- Active internal identity.

### Process

1. Resolve current IdentityId.
2. Find the associated athlete profile.
3. Return profile information.

### Expected Result

The athlete profile belonging to the current authenticated user.

### Error Scenarios

- Unauthenticated: 401.
- Inactive identity: 403.
- Profile not found: 404.
- Unexpected error: 500.

The endpoint must not permit access to another athlete's private measurements.

## UC-003: UpdateAthlete

**Actor:** Authenticated athlete.

### Preconditions

- Valid authentication.
- Active identity.
- Athlete profile exists.
- Update includes the expected concurrency version.

### Process

1. Resolve authenticated IdentityId.
2. Retrieve the associated athlete.
3. Validate the update request.
4. Check expected concurrency version.
5. Enforce username uniqueness if changed.
6. Invoke domain update methods.
7. Persist changes.
8. Update concurrency version.
9. Return the updated profile.

### Expected Result

The athlete profile is updated successfully.

### Error Scenarios

- Unauthenticated: 401.
- Forbidden: 403.
- Profile not found: 404.
- Invalid data: 422.
- Username conflict: 409.
- Missing required concurrency precondition: 428.
- Stale concurrency precondition: 412.
- Unexpected failure: 500.

Partial updates must not accidentally overwrite unspecified fields.

Nullable optional fields must support an explicit operation to clear their stored value.

---

# 7. API Contracts

All endpoints must use:

`/api/v1`

All Athlete endpoints must require authentication and an Active internal identity.

## API-001: Create Athlete

**POST /api/v1/athletes**

### Request

```json
{
  "username": "pace_runner",
  "displayName": "Pace Runner",
  "heightCm": 180,
  "weightKg": 82.5,
  "preferredDistanceUnit": "Kilometers"
}
```

### Success

HTTP 201 Created.

```json
{
  "id": "70a42c93-dbee-4427-8748-48ed22f13ac8",
  "username": "pace_runner",
  "displayName": "Pace Runner",
  "heightCm": 180,
  "weightKg": 82.5,
  "preferredDistanceUnit": "Kilometers",
  "createdAtUtc": "2026-11-22T18:00:00Z",
  "updatedAtUtc": "2026-11-22T18:00:00Z"
}
```

The response must include a Location header referencing the newly created profile resource where supported.

The server must associate the profile with the authenticated identity.

The request must not accept IdentityId.

## API-002: Get Current Athlete

**GET /api/v1/athletes/me**

### Success

HTTP 200 OK.

```json
{
  "id": "70a42c93-dbee-4427-8748-48ed22f13ac8",
  "username": "pace_runner",
  "displayName": "Pace Runner",
  "heightCm": 180,
  "weightKg": 82.5,
  "preferredDistanceUnit": "Kilometers",
  "createdAtUtc": "2026-11-22T18:00:00Z",
  "updatedAtUtc": "2026-11-22T18:00:00Z"
}
```

Return an ETag header representing the current profile version.

The response must not expose internal persistence information.

## API-003: Update Current Athlete

**PATCH /api/v1/athletes/me**

### Request

```json
{
  "displayName": "Pace Athlete",
  "weightKg": 80,
  "preferredDistanceUnit": "Miles"
}
```

### Preconditions

The client must send the ETag previously obtained from the server using the If-Match HTTP header.

For example:

`If-Match: "profile-version-token"`

The actual ETag value must be generated by the server and must not expose sensitive information.

### Success

HTTP 200 OK.

The response must contain the updated athlete profile and new ETag.

### Partial Update Rules

- Only supplied fields may be changed.
- Missing fields must remain unchanged.
- Explicit null must clear optional measurements.
- Required fields must not be cleared.
- Empty request bodies must be rejected.
- Unsupported properties must be handled consistently.
- The update must be atomic.

Use a typed partial-update contract that distinguishes omitted properties from explicit null values.

Do not adopt JSON Patch automatically unless its complexity is justified.

## API-004: Existing API Compatibility

The implementation must preserve all existing endpoints established by SPEC-001 and SPEC-002.

Do not modify the existing authentication contracts without a documented reason.

---

# 8. Validation Requirements

Use FluentValidation in Application.

Validation rules must be shared consistently between creation and update use cases where appropriate.

Required validation coverage:

- Username length.
- Username characters.
- Username normalization.
- Reserved usernames.
- DisplayName length.
- Empty strings.
- Invalid height.
- Invalid weight.
- Unsupported distance units.
- Missing required fields.
- Invalid partial update requests.

Domain invariants must remain protected even if an application validator is bypassed.

Validation must not depend on EF Core.

Database-backed uniqueness checks must be handled in the application and protected by database constraints.

---

# 9. Error Handling

The feature MUST reuse the centralized error-handling infrastructure implemented in SPEC-002.

Do not introduce an Athlete-specific middleware.

Do not duplicate exception-to-HTTP mapping in individual endpoints.

All applicable errors must follow RFC 7807-compatible Problem Details responses.

Required fields:

- type.
- title.
- status.
- detail.
- instance.

Required extensions:

- errorCode.
- traceId.

## ERR-001: Athlete Not Found

HTTP 404.

Error code:

`ATHLETE_NOT_FOUND`

## ERR-002: Athlete Already Exists

HTTP 409.

Error code:

`ATHLETE_ALREADY_EXISTS`

## ERR-003: Username Already Taken

HTTP 409.

Error code:

`USERNAME_ALREADY_TAKEN`

## ERR-004: Validation Failure

HTTP 422.

Error code:

`VALIDATION_ERROR`

The response must contain field-level validation errors.

## ERR-005: Unauthorized Access

HTTP 401.

Error code:

`UNAUTHORIZED`

## ERR-006: Forbidden Access

HTTP 403.

Error code:

`FORBIDDEN`

## ERR-007: Concurrency Conflict

HTTP 412 when If-Match does not match the current profile version.

Error code:

`ATHLETE_CONCURRENCY_CONFLICT`

HTTP 428 when the required If-Match precondition is missing.

Error code:

`PRECONDITION_REQUIRED`

## ERR-008: Internal Server Error

HTTP 500.

Error code:

`INTERNAL_SERVER_ERROR`

Unexpected exception details must not be exposed.

## ERR-009: Example Problem Details

```json
{
  "type": "https://api.pace.app/problems/username-already-taken",
  "title": "Username Already Taken",
  "status": 409,
  "detail": "The requested username is not available.",
  "instance": "/api/v1/athletes",
  "errorCode": "USERNAME_ALREADY_TAKEN",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

Expected failures must use the existing application result or exception taxonomy.

Do not use exception messages to determine HTTP status codes.

Database uniqueness violations must be translated into the correct known business conflict only when the violated constraint can be identified reliably.

---

# 10. Persistence Requirements

Use PostgreSQL and Entity Framework Core.

Suggested schema:

`athletes`

Suggested table:

`athletes.athletes`

## Required Columns

- id UUID PRIMARY KEY.
- identity_id UUID NOT NULL.
- username VARCHAR(24) NOT NULL.
- display_name VARCHAR(60) NOT NULL.
- height_cm NUMERIC NULL.
- weight_kg NUMERIC NULL.
- preferred_distance_unit VARCHAR NOT NULL.
- created_at_utc TIMESTAMPTZ NOT NULL.
- updated_at_utc TIMESTAMPTZ NOT NULL.
- version UUID NOT NULL.

## Required Constraints

- Primary key on id.
- Unique constraint on identity_id.
- Case-insensitive uniqueness for normalized username.
- NOT NULL constraints for required fields.
- Concurrency token configuration for version.

Define appropriate decimal precision for physical measurements.

Database migration must be version-controlled.

## Persistence Ownership

The Athletes module must own its persistence data.

IdentityId references the internal identity created by SPEC-002.

The Athlete module must not directly query Identity's private persistence implementation.

Coordinate account validity through the existing authentication and authorization abstractions.

Do not introduce direct cross-context DbContext access.

## Concurrency

Implement optimistic concurrency using the profile version.

Concurrent updates using stale versions must fail.

A failed concurrency check must not silently overwrite another successful update.

---

# 11. Security and Privacy

## SEC-001: Authentication

All Athlete endpoints must require a valid authenticated user.

## SEC-002: Authorization

Users may only create, retrieve, and modify their own athlete profile.

## SEC-003: Identity Ownership

IdentityId must be resolved from the trusted authenticated context.

Never trust client-provided identity ownership.

## SEC-004: Sensitive Measurements

Height and weight must be treated as private personal data.

Do not expose these fields through public profile APIs.

## SEC-005: Logging

Do not log complete athlete profile request bodies.

Avoid including physical measurements and personally identifying details in diagnostic logs.

## SEC-006: Input Handling

All input must be validated.

Use parameterized queries and supported ORM mechanisms.

## SEC-007: Future Privacy

Public profile functionality must be introduced through a separate specification with explicit privacy controls.

---

# 12. User Stories

## US-001: Create Athlete Profile

As an authenticated PACE user, I want to create my runner profile so that I can begin using the platform.

Acceptance criteria:

1. Only authenticated active users may create profiles.
2. A profile is linked to the current internal identity.
3. Username is unique.
4. Physical measurements are optional.
5. A successful request returns HTTP 201.
6. Duplicate profiles are rejected.

## US-002: View My Profile

As an athlete, I want to retrieve my profile so that I can see my personal information and preferences.

Acceptance criteria:

1. Authentication is required.
2. Only my own profile is returned.
3. The response matches the API contract.
4. A missing profile returns HTTP 404.
5. A concurrency ETag is returned.

## US-003: Update My Profile

As an athlete, I want to update my information so that my profile remains accurate.

Acceptance criteria:

1. I can update my display name.
2. I can update my username if available.
3. I can update physical measurements.
4. I can clear optional physical measurements.
5. I can change distance preferences.
6. Only explicitly provided fields are changed.
7. Concurrency conflicts are detected.
8. Successful changes generate a new ETag.

## US-004: Protect My Data

As an athlete, I want my private information to remain accessible only to me.

Acceptance criteria:

1. Anonymous requests are rejected.
2. Inactive identities are denied.
3. Ownership is derived from trusted authentication context.
4. Physical measurements are not exposed publicly.

## US-005: Consistent Error Responses

As a Flutter developer, I want profile-related failures to follow a consistent Problem Details contract so that the application can handle errors predictably.

Acceptance criteria:

1. All applicable errors use Problem Details.
2. Recognized errors contain stable error codes.
3. Validation failures include field-level errors.
4. Trace identifiers are included.
5. No sensitive implementation details are exposed.

---

# 13. Edge Cases

The implementation must handle:

1. Creating a second profile for the same identity.
2. Concurrent profile creation.
3. Duplicate usernames.
4. Username case differences.
5. Reserved usernames.
6. Blank display names.
7. Invalid height.
8. Invalid weight.
9. Unsupported distance units.
10. Missing required fields.
11. Missing JWT.
12. Expired JWT.
13. Suspended identity.
14. Deactivated identity.
15. Profile not found.
16. Updating with a stale ETag.
17. Updating without If-Match.
18. Updating with an empty request.
19. Clearing optional physical measurements.
20. Attempting to clear required fields.
21. Concurrent username updates.
22. PostgreSQL temporarily unavailable.
23. Unexpected persistence errors.
24. Requests containing unsupported properties.
25. Unicode display names.

Each scenario must have a documented outcome and relevant automated coverage.

---

# 14. Testing Requirements

## 14.1 Unit Tests

Implement tests for:

- Athlete creation.
- Username normalization.
- Username rules.
- Reserved username rejection.
- Display name validation.
- Height validation.
- Weight validation.
- Distance unit validation.
- Athlete update behavior.
- Domain invariants.
- Optional measurement clearing.
- Concurrency-version changes.
- Application use cases.

## 14.2 Integration Tests

Use PostgreSQL Testcontainers.

Verify:

- Athlete persistence.
- Athlete retrieval.
- Athlete updates.
- Database uniqueness constraints.
- Duplicate profile rejection.
- Username case-insensitive uniqueness.
- Concurrent creation behavior.
- Concurrent update behavior.
- ETag handling.
- Authentication requirements.
- Authorization requirements.
- Problem Details response contracts.
- Database migrations.

Tests must not depend on production authentication credentials.

## 14.3 Architecture Tests

Validate:

1. Domain has no infrastructure dependencies.
2. Application does not depend on Infrastructure.
3. Application does not depend on Presentation.
4. Infrastructure does not depend on Presentation.
5. API endpoints do not access DbContext directly.
6. Athlete domain models do not contain HTTP concepts.
7. Athlete application handlers do not return ProblemDetails objects.
8. The existing Clean Architecture dependency rules remain valid.

---

# 15. Non-Functional Requirements

## NFR-001: Maintainability

Athlete business rules must remain inside Domain.

## NFR-002: Testability

Domain behavior must be testable without PostgreSQL.

## NFR-003: Security

Users must not access or modify another athlete's private profile.

## NFR-004: Reliability

Concurrent profile creation and updates must preserve consistency.

## NFR-005: Performance

IdentityId and Username must have appropriate database indexes.

## NFR-006: Observability

Unexpected failures must be traceable using the existing logging and tracing infrastructure.

## NFR-007: Compatibility

All existing functionality from SPEC-001 and SPEC-002 must remain operational.

## NFR-008: Extensibility

The Athlete domain must support future integration with Activities and Statistics without requiring authentication-specific dependencies.

---

# 16. Prohibited Practices

The implementation MUST NOT:

1. Reimplement authentication.
2. Modify the existing JWT authentication architecture without justification.
3. Access Identity tables directly from Athlete handlers.
4. Trust client-provided IdentityId.
5. Implement athlete business rules inside endpoints.
6. Access DbContext directly from API endpoints.
7. Introduce generic repositories.
8. Introduce a separate exception middleware.
9. Return custom error structures inconsistent with Problem Details.
10. Expose raw exception messages.
11. Implement social features.
12. Implement running activity functionality.
13. Add unnecessary external dependencies.
14. Introduce microservices.
15. Introduce Kafka or Redis.
16. Violate Clean Architecture dependencies.
17. Generate placeholder tests without meaningful assertions.

---

# 17. Success Criteria

SC-001: Authenticated users can create athlete profiles.

SC-002: Each internal identity owns at most one profile.

SC-003: Usernames are unique and normalized.

SC-004: Users can retrieve their own profile.

SC-005: Users can update their profile.

SC-006: Optional measurements can be updated and cleared.

SC-007: Invalid input is rejected.

SC-008: Inactive identities are denied access.

SC-009: Concurrency conflicts are detected.

SC-010: Database uniqueness constraints work.

SC-011: Athlete data persists correctly in PostgreSQL.

SC-012: API responses match documented contracts.

SC-013: Errors use centralized Problem Details.

SC-014: Private measurements are not exposed to other users.

SC-015: Unit tests pass.

SC-016: Integration tests pass.

SC-017: Architecture tests pass.

SC-018: The complete solution builds successfully.

SC-019: SPEC-001 and SPEC-002 remain functional.

SC-020: The module is ready for integration with Running Activities.

---

# 18. Definition of Done

SPEC-003 is complete when:

- The Athlete domain is implemented.
- Athlete creation works.
- Athlete retrieval works.
- Athlete updates work.
- Username uniqueness is enforced.
- Identity ownership is protected.
- Optional physical measurements are supported.
- Optimistic concurrency works.
- PostgreSQL migrations are included.
- Problem Details responses are consistent.
- Unit tests pass.
- Integration tests pass.
- Architecture tests pass.
- OpenAPI contracts are documented.
- No unrelated business functionality is introduced.

The implementation must extend the existing PACE solution.

It must not recreate the project structure, authentication system, persistence foundation, or global error-handling middleware established by previous specifications.