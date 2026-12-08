# Feature Specification: SPEC-003 — Athlete Profile Management

**Feature Branch**: Not created; no branch-creation hook is configured.
**Feature ID**: 003-athlete-profile
**Created**: 2026-11-28
**Status**: Ready for technical planning — clarification resolved
**Input**: User-provided SPEC-003 Athlete Profile Management document, preserved verbatim in [source-request.md](source-request.md). This specification organizes its product requirements; its mandatory technical and public-interface constraints remain binding planning inputs, with error-code names superseded by the accepted clarification below.

## Clarifications

### Session 2026-11-28

- Q: ¿Qué convención deben seguir los códigos de error de Athlete? → A: Opción A: usar minúsculas para todos los códigos, conservar los códigos compartidos de SPEC-002 y añadir los códigos específicos de Athlete en lowercase snake_case. La validación semántica de Athlete conserva 422; los endpoints existentes mantienen sus contratos.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create my athlete profile (Priority: P1)

As an authenticated active PACE user, I want to create my personal running profile to start using future running features with my own preferences.

**Why this priority**: Profile creation establishes the single athlete identity on which all later profile actions depend.
**Independent Test**: A registered active user creates a profile with a unique username and display name, with and without measurements; retrieve the result and verify the owner, defaults and creation outcome. Attempt duplicate and concurrent creates and confirm no duplicate profile or orphan record survives.

**Acceptance Scenarios**:

1. **Given** an active registered identity without a profile, **When** valid username and display name are submitted, **Then** one profile is created for that identity, optional measurements are absent unless supplied, and distance preference defaults to Kilometers.
2. **Given** a successful creation, **When** the response is received, **Then** it identifies the created profile and its current revision and provides a location from which the caller can retrieve their profile.
3. **Given** an existing profile, **When** its owner submits another create request, **Then** creation is rejected as an existing-profile conflict and the original profile is unchanged.
4. **Given** simultaneous valid creates for one identity, **When** they complete, **Then** exactly one succeeds and the other requests report existing-profile conflicts; one profile remains.
5. **Given** simultaneous creates by different identities requesting the same normalized username, **When** they complete, **Then** exactly one succeeds and the others report username-taken conflicts.

### User Story 2 - View my profile (Priority: P1)

As an athlete, I want to retrieve my own information, preferences and profile revision so that I can view and safely edit my profile.

**Why this priority**: Reading the current state is needed to recover uncertain mobile outcomes and obtain the revision required for updates.
**Independent Test**: Retrieve an existing profile as its owner and compare every documented response field. Retrieve as an eligible identity without a profile and confirm the distinct missing-profile outcome with no new record.

**Acceptance Scenarios**:

1. **Given** an active identity with a profile, **When** the current profile is requested, **Then** only that identity's athlete profile is returned with its current revision.
2. **Given** an active registered identity without a profile, **When** the current profile is requested, **Then** the result is profile-not-found and no profile is created.
3. **Given** persisted profile data, **When** it is retrieved in a later independent request, **Then** values and timestamps match the last successful change; reads do not change the revision or timestamps.

### User Story 3 - Update selected profile information safely (Priority: P2)

As an athlete, I want to change selected profile fields without losing other fields or overwriting a newer change from another device.

**Why this priority**: Editing is useful after creation and must protect concurrent mobile sessions from lost updates.
**Independent Test**: Retrieve a revision, update a subset of fields, and verify omitted fields remain unchanged. Clear measurements explicitly and race two updates using the same revision to verify at most one state-changing update succeeds.

**Acceptance Scenarios**:

1. **Given** a profile and its current revision, **When** a valid subset of editable fields is submitted with that revision, **Then** all requested changes are saved atomically and omitted fields remain unchanged.
2. **Given** stored height or weight, **When** the owner explicitly clears either optional measurement, **Then** that value is absent on the subsequent read and all other omitted values are preserved.
3. **Given** required username, display name and distance preference, **When** a request attempts to clear one, **Then** the request is rejected with field-level validation failures and no fields change.
4. **Given** another successful profile update, **When** a caller submits the previously observed revision, **Then** the stale update is rejected and the newer stored state remains intact.
5. **Given** an update without the required revision, **When** it is submitted, **Then** it is rejected as precondition-required without mutation.
6. **Given** two state-changing updates with one current revision, **When** they execute concurrently, **Then** at most one succeeds and the other receives a stale-revision failure; neither response silently overwrites the winner.
7. **Given** any invalid supplied field or a username conflict, **When** an update is rejected, **Then** none of the submitted changes is persisted and the revision is unchanged.
8. **Given** a supplied subset whose normalized values all match the stored values, **When** the current revision is valid, **Then** the profile is returned unchanged and its revision and update timestamp are retained.

### User Story 4 - Keep my profile private (Priority: P1)

As an athlete, I want only my authenticated active account to access or modify my personal profile and measurements.

**Why this priority**: Ownership and privacy are required for every create/read/update journey, rather than a later optional security feature.
**Independent Test**: Exercise all three operations anonymously, with inactive and unregistered identities, and using two separate owners; assert that another owner's profile and measurements are never read or changed.

**Acceptance Scenarios**:

1. **Given** no valid authentication, **When** any athlete operation is requested, **Then** it is denied using the existing authentication challenge behavior.
2. **Given** an inactive identity, **When** any athlete operation is requested, **Then** access is forbidden even if the identity already owns a profile.
3. **Given** valid external sign-in without a registered local identity, **When** an athlete operation is requested, **Then** registration is required; neither a local identity nor an athlete profile is created implicitly.
4. **Given** two owners, **When** a caller supplies or forges owner information, **Then** it cannot select another owner; unsupported ownership fields are rejected and the trusted current identity determines ownership.
5. **Given** measurements in a profile, **When** errors, diagnostic records and public interfaces are inspected, **Then** height, weight and complete profile request bodies are not exposed.

### User Story 5 - Handle profile failures consistently (Priority: P1)

As a mobile client developer, I want predictable profile failures so that the client can distinguish invalid input, missing profiles, uniqueness conflicts, stale changes and authentication failures.

**Why this priority**: A stable error contract is needed to integrate the profile journeys with the existing client-facing failure handling.
**Independent Test**: Exercise each documented negative scenario and verify its classification, stable machine-readable code, trace reference, field errors where applicable and absence of sensitive details, without changing existing endpoint contracts.

**Acceptance Scenarios**:

1. **Given** a recognized profile failure, **When** an error document is returned, **Then** it includes a stable type/category, title, status, safe detail, request path, error code and trace reference using the existing shared error shape.
2. **Given** well-formed but invalid profile fields, **When** create/update is attempted, **Then** field-level validation failures identify the invalid fields without exposing submitted private values.
3. **Given** a conflict, stale revision, missing precondition or temporary persistence failure, **When** a request fails, **Then** its documented distinct outcome is returned rather than an arbitrary server error.
4. **Given** an unexpected fault, **When** a response is produced, **Then** it contains safe error information and a trace reference, not raw exception details, query text, tokens or connection data.
5. **Given** any response path, **When** it finishes, **Then** it contains at most one error document and preserves applicable authentication and concurrency headers.

### Edge Cases

| Scenario | Required outcome |
| --- | --- |
| Second or concurrent profile creation for one identity | Existing-profile conflict; exactly one profile, unchanged owner |
| Username collision on creation or rename, including case variants | Username-taken conflict; losing operation causes no partial mutation |
| Uppercase username input | Normalize ASCII letters to lowercase before applying canonical rules/uniqueness |
| Leading/trailing username whitespace, invalid characters/length or reserved name | Field validation failure; never trim username into acceptance |
| Blank/invalid display name, including Unicode boundaries | Field validation failure using the documented scalar/whitespace rules |
| Height/weight outside allowed range or unsupported precision | Field validation failure; no silent rounding/clamping |
| Unsupported or null distance preference | Field validation failure; omission on creation defaults to Kilometers |
| Missing required create fields | Field validation failure when the body is well formed |
| Missing, expired or invalid authentication | Existing authentication denial/challenge behavior |
| Suspended/deactivated/inactive local identity | Forbidden, without introducing a new account administration workflow |
| Authenticated external subject without registered local identity | Existing identity-registration-required outcome; no implicit registration |
| Current profile absent | Profile-not-found for read/update |
| Missing expected revision | Precondition-required; no write |
| Stale revision or concurrent losing update | Stale-precondition conflict; never overwrite the current state |
| Malformed/unsupported revision selector | Invalid-request outcome; never bypass concurrency protection |
| Missing body or malformed request syntax | Existing invalid-request behavior |
| Empty well-formed update object or unsupported property | Reject explicitly; no silent ignore or mutation |
| Explicit null optional measurement | Clear that measurement only |
| Explicit null required field | Validation failure; whole update rejected |
| Temporary persistence outage | Existing service-unavailable outcome; no private details |
| Unexpected persistence/constraint fault | Unexpected-server-error unless a known violated constraint is identified reliably |
| Retry after an uncertain create/update response | Read the current profile/revision to reconcile; duplicate create remains a conflict and stale update never replays silently |
| No-op update with a valid revision | Return unchanged profile/revision; do not invent a state change |

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: An authenticated active registered PACE identity MUST be able to create, retrieve and update only its own athlete profile. An identity MAY exist without a profile and MUST own at most one profile.
- **FR-002**: Profile ownership MUST be derived from the trusted current identity and remain immutable. Clients MUST NOT supply or alter the internal owner identifier.
- **FR-003**: Athlete functionality MUST reuse established identity eligibility and authentication behavior; read operations MUST NOT create identities or profiles implicitly. Inactive identities are forbidden and unregistered local identities receive the existing registration-required outcome.
- **FR-004**: Creation MUST require username and display name; height/weight are optional and preferred distance unit defaults to Kilometers when omitted. A successful create returns the profile, its current revision and a resource location.
- **FR-005**: Username MUST normalize ASCII uppercase to lowercase and then contain 3–24 ASCII characters, start with a lowercase letter, and otherwise contain only lowercase letters, digits, underscores or periods. Any whitespace, including leading/trailing whitespace, MUST be rejected rather than trimmed.
- **FR-006**: Canonical usernames MUST be unique regardless of input case. Reserved usernames MUST be rejected after normalization. The initial reserved set is admin, administrator, support, pace, system, official and root.
- **FR-007**: Display name MUST have 2–60 Unicode scalar values after trimming outer Unicode whitespace, support accents and other Unicode text, reject blank values/control characters and preserve internal spacing. It need not be unique.
- **FR-008**: Optional height MUST use centimeters and be within 80–250 inclusive; optional weight MUST use kilograms and be within 20–350 inclusive. Both accept at most two fractional decimal places and MUST reject excessive precision rather than silently round. These are revisable MVP data-quality limits, not health advice.
- **FR-009**: Preferred distance unit MUST be Kilometers or Miles. The preference describes presentation and MUST NOT redefine the canonical units of stored measurements or future physical distances.
- **FR-010**: Profile reads MUST return stable athlete id, username, display name, height, weight, distance preference, creation/update timestamps and current revision; they MUST NOT expose the internal ownership key or persistence internals. Measurements are visible only to the owner.
- **FR-011**: Updates MUST modify only explicitly supplied editable fields. Omitted fields are preserved, explicit null clears optional height/weight, and required fields MUST NOT be cleared.
- **FR-012**: Missing bodies, malformed syntax, unsupported properties and empty update objects MUST be rejected consistently; clients MUST NOT rely on unknown fields being silently ignored.
- **FR-013**: Profile updates MUST require the current opaque server-issued revision. Missing and stale revisions MUST have distinct precondition outcomes. Revision information MUST NOT expose sensitive data or let clients disable concurrency protection.
- **FR-014**: Every successful state-changing update MUST atomically save all changes, advance the revision and update the modification timestamp; the stable athlete id, owner and creation timestamp MUST remain unchanged. Rejected and no-op operations MUST NOT change state/revision/timestamps.
- **FR-015**: Concurrent creation MUST preserve both one-profile-per-identity and canonical username uniqueness. Concurrent rename/update MUST preserve uniqueness and reject losing stale revisions without partial changes or silent overwrites.
- **FR-016**: Username availability checks MUST NOT be the only protection against races. Stored data MUST independently enforce owner and normalized-username uniqueness and protect required fields and identity association.
- **FR-017**: Unknown profiles, duplicate owner profiles, taken usernames, invalid fields, missing revisions and stale revisions MUST produce distinguishable known outcomes with stable error codes.
- **FR-018**: All applicable failures MUST use the existing shared error document shape, trace correlation and single-response mechanism. Semantic athlete field-validation failures use the supplied document's 422 contract; syntax/binding failures retain the established invalid-request contract.
- **FR-019**: All error codes MUST use lowercase snake_case. Athlete-specific failures MUST use athlete_not_found, athlete_already_exists, username_already_taken, validation_error, athlete_concurrency_conflict and precondition_required as defined below. Shared failures MUST preserve SPEC-002 codes and statuses: authentication_required, access_denied, identity_disabled, identity_registration_required, invalid_request, unsupported_media_type, payload_too_large, rate_limit_exceeded, service_unavailable and internal_error. Uppercase names in source-request.md are superseded by this accepted decision; no uppercase wire aliases or changes to existing endpoint contracts are introduced.
- **FR-020**: Authentication challenges and required concurrency/resource-location headers MUST remain meaningful. New athlete errors MUST NOT duplicate error-writing logic or weaken the handling established by SPEC-002.
- **FR-021**: Height, weight, complete profile bodies, raw exception details, tokens, connection strings and internal queries MUST NOT appear in public profile surfaces or diagnostic output. Unexpected failures remain traceable through safe correlation metadata.
- **FR-022**: The create/current-read/current-update interfaces and all success, validation, conflict, authorization and revision outcomes MUST be documented for mobile integration, including the exact endpoints and headers mandated in source-request.md.
- **FR-023**: Existing SPEC-001/SPEC-002 successful behavior and published authentication contracts MUST remain operational. This feature MUST NOT redefine how users authenticate, register local identities, or manage passwords.
- **FR-024**: Profile data MUST persist across independent requests/service restarts. Identity owns identity lifecycle; athlete operations MUST use approved identity contracts and MUST NOT inspect another module's private storage directly.
- **FR-025**: Every documented edge case MUST have meaningful automated acceptance coverage. Business invariants MUST be verifiable independently of persistent storage; ownership, uniqueness, persistence and concurrency MUST be verified against real infrastructure; existing architectural boundaries/regressions MUST remain verified.

### Accepted failure-code contract

This table records observable outcomes; all responses reuse the existing shared error document. Uppercase examples in source-request.md are retained as historical input, not as alternate wire codes.

| Failure | Status | Canonical errorCode |
| --- | --- | --- |
| Current athlete profile not found | 404 | athlete_not_found |
| Profile already exists for the current identity | 409 | athlete_already_exists |
| Canonical username is already taken | 409 | username_already_taken |
| Well-formed but semantically invalid athlete fields or empty update object | 422 | validation_error |
| Missing required update revision | 428 | precondition_required |
| Supplied revision is stale | 412 | athlete_concurrency_conflict |
| Missing/invalid user authentication | 401 | authentication_required |
| Insufficient permission | 403 | access_denied |
| Inactive local identity | 403 | identity_disabled |
| Local identity registration required | 409 | identity_registration_required |
| Malformed body, unknown property or malformed revision selector | 400 | invalid_request |
| Unsupported request content type | 415 | unsupported_media_type |
| Managed-pipeline oversized request | 413 | payload_too_large |
| Applicable request limit exceeded | 429 | rate_limit_exceeded |
| Known temporary persistence unavailability | 503 | service_unavailable |
| Unexpected/unclassified server failure | 500 | internal_error |

Existing identity endpoints continue to emit validation_failed with 400 for their semantic validation errors. Athlete's explicit 422 validation_error outcome is additive and does not change that behavior. A rejected revision/validation/conflict outcome never mutates profile state.

### Key Entities

- **Athlete profile**: Stable profile id and immutable internal identity association, canonical unique username, display name, optional private height/weight, distance preference, UTC creation/update timestamps and opaque revision. One per internal identity; identity may have none.
- **Username**: Canonical lowercase ASCII public identifier constrained by length, character, reserved-name and uniqueness rules; no search/public-profile feature is implied.
- **Physical measurements**: Optional current height in centimeters and weight in kilograms with bounds/precision; clearing a value removes it from the current profile. No history is retained by this feature.
- **Profile revision**: Opaque server-managed version used for optimistic edits; updated only by committed state changes. It identifies current state, not authentication or ownership.
- **Existing local identity**: External dependency supplying the trusted local owner and eligibility. Athlete functionality neither owns nor creates authentication credentials/account states.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every eligible-user creation acceptance scenario returns a persisted profile with the requested valid fields and documented defaults; each ineligible-user scenario is denied without writes.
- **SC-002**: Twenty simultaneous creates for one identity result in exactly one profile and one successful creation. Twenty different identities requesting one canonical username produce one owner of that username; other attempts report conflicts without orphan profiles.
- **SC-003**: Every current-profile read returns only the caller's stored data and revision; absent-profile reads create zero records.
- **SC-004**: Every partial-update scenario changes exactly the supplied valid fields; explicit optional-value clearing works and every omitted field remains unchanged.
- **SC-005**: For two state-changing requests based on one revision, exactly one commits and the other is rejected as stale. Missing/stale precondition scenarios leave stored state unchanged.
- **SC-006**: All username/name/measurement/unit boundary and invalid-input scenarios are rejected with the documented outcome; no rejected operation changes the profile or its revision.
- **SC-007**: All anonymous, inactive-identity and cross-owner scenarios disclose zero private measurements and permit zero unauthorized changes; seeded sensitive values appear in neither responses to other users nor diagnostic captures.
- **SC-008**: Every required failure category has the documented stable code and trace reference and, where applicable, grouped field errors. Exactly one error document is produced whenever a body is permitted; codes and statuses match the accepted table below.
- **SC-009**: All successful profile creation/update results survive a later independent read/restart with the same identity association, values and current revision.
- **SC-010**: Every existing SPEC-001/SPEC-002 regression and applicable architecture acceptance gate continues passing. All new acceptance tests/build checks pass before the feature is complete.

## Assumptions

- This invocation specifies one feature only. It does not implement production code, generate migrations or write the technical plan/task breakdown. source-request.md preserves all supplied technical requirements for the planning phase, including the existing four projects, boundary ownership, persistence stack, validators, error infrastructure, endpoint methods/paths/statuses, ETag/If-Match and testing tools.
- The supplied endpoint contract remains binding: create under the athlete collection, current read/update under the current-owner resource. Semantic invalid input is distinct from malformed requests. No existing identity endpoint is silently migrated to the athlete validation status.
- Username character rules apply after ASCII lowercase normalization; username whitespace is always rejected. The seven suggested reserved values are the initial complete set, revisable by an explicit product rule change.
- Display-name length counts Unicode scalar values, not UTF-16 code units or visual grapheme clusters. Trim outer whitespace, preserve internal spacing and accents without transliteration, and reject control characters. Athlete display name is independent of the existing local identity's display name; updating either does not update the other implicitly.
- Two decimal places are the default interpretation of reasonable measurement precision. Measurement bounds are revisable through an explicit versioned business-rule change rather than requiring runtime configuration of domain behavior.
- A valid external user without a registered local identity receives the existing identity-registration-required outcome. This feature does not add suspension/reactivation endpoints or new identity states; any inactive state denies athlete access.
- A create retry after uncertain delivery may return existing-profile conflict; the client reconciles by reading its own profile. An update retry must reconcile the current revision instead of silently replaying a stale change. Separate request-replay storage is not required for this feature because rejected duplicates cannot create extra state.
- Profile revision is returned on creation as well as reads/updates. Only an exact current revision authorizes updates; wildcard/weak/malformed revision selectors must not bypass this protection. Detailed syntax mapping belongs in planning and must retain the documented distinct missing/stale outcomes.
- The accepted error-code policy supersedes the uppercase examples in source-request.md only. All other supplied interface and implementation constraints remain binding. Athlete semantic validation uses validation_error with 422; existing identity validation retains validation_failed with 400. Shared type identifiers, traceId behavior and authentication challenge semantics remain unchanged; technical integration is detailed during planning.
- Out of scope: activities, GPS/routes/statistics, social relationships/public search/rankings, images/uploads, training/device integrations, body/weight history, notifications, account deletion/admin endpoints, custom authentication/passwords, distributed messaging, new services and unrelated infrastructure. Domain events require an actual consumer/documented reason; none is assumed here.
