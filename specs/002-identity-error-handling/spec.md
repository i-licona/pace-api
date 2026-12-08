# Feature Specification: SPEC-002 — Identity and Consistent Errors

**Feature Branch**: Not created; feature directory is independent of Git branches.
**Created**: 2026-11-11
**Status**: Implemented and locally verified (2026-11-22); maintainer ADR review pending
**Input**: Generate the technical implementation plan for SPEC-002, prioritizing centralized errors, external sign-in and internal identity persistence while preserving SPEC-001. Mandatory technical decisions are captured in plan.md, not embedded in stakeholder requirements.

## Clarifications

### Session 2026-11-11

- Q: ¿Qué cuerpo debe devolver `/health/ready` cuando la base de datos no está disponible? → A: Opción A: devolver Problem Details en el 503 y actualizar las pruebas correspondientes; conservar la ruta, el estado 503 y la respuesta saludable actual.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Understand and diagnose failures (Priority: P1)

As a mobile client developer or support operator, I need predictable, safe errors so clients can react consistently and support can correlate incidents.

**Why this priority**: Every subsequent feature depends on a trustworthy failure contract.
**Independent Test**: Exercise errors through a test-host-only endpoint set without requiring identity or database features.
**Acceptance Scenarios**:
1. Given an unexpected failure, when a request fails, then the client receives one safe error document with a stable category and a trace reference.
2. Given an expected conflict, missing resource or invalid business operation, when the application rejects an operation, then the documented category and status agree.
3. Given an unknown path, unsupported method or exhausted request limit, when no exception occurs, then the same error structure is returned and protocol headers are preserved.
4. Given a production error, when the response and diagnostic logs are inspected, then credentials, tokens, database statements and raw exception messages are absent.
5. Given an unavailable database, when anonymous readiness is requested, then the response is 503 with the shared error document, trace reference and service_unavailable code; with a healthy database, the existing 200 response remains unchanged.

### User Story 2 - Correct invalid input (Priority: P1)

As a client user, I need actionable field errors before any state changes occur.

**Why this priority**: Invalid mobile input must not produce server errors or partial writes.
**Independent Test**: Submit invalid registration inputs and malformed requests; verify rejection before persistence.
**Acceptance Scenarios**:
1. Given multiple invalid fields, when a request is submitted, then all applicable safe field messages are returned in one consistent document.
2. Given malformed, missing, oversized or unsupported request content, when binding fails, then the documented client error is returned without exposing parser details.

### User Story 3 - Sign in and establish a local identity (Priority: P2)

As an athlete, I need external sign-in connected to a stable PACE account without PACE storing my password.

**Why this priority**: Identity enables future private athlete data without building password management.
**Independent Test**: Validate signed tokens and run repeated/concurrent registration against a real disposable database.
**Acceptance Scenarios**:
1. Given a valid user access token and valid display name, when registration is repeated or races concurrently, then exactly one local user and external identity association exist and the same local identifier is returned.
2. Given a missing, expired or invalid token, when protected operations are requested, then access is denied with the authentication challenge intact.
3. Given a valid user lacking the required permission or a disabled local account, when an operation is requested, then access is forbidden without misreporting an authentication failure.
4. Given a registered user, when the current identity is read, then PACE returns only that user's public identity fields.

### Edge Cases

- Responses already started, disconnected clients and bodyless methods must not receive appended or duplicate error documents.
- Unsupported Accept headers, framework-generated statuses and authentication short circuits require the same deterministic handling.
- External identities are matched by trusted issuer plus subject, never by email.
- Provider outages, signing-key rotation, duplicate registration, database unavailability and concurrency conflicts must have explicit outcomes.
- When the database is unavailable, `/health/ready` returns HTTP 503 using the shared Problem Details contract with traceId and errorCode service_unavailable; its route, anonymous access and healthy HTTP 200 payload remain unchanged.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: All applicable API failures MUST expose a consistent error document with status, category, safe explanation, request path, trace reference and stable machine-readable code.
- **FR-002**: Expected application rejections and unexpected failures MUST have explicit, distinct mappings.
- **FR-003**: Invalid input MUST provide grouped field errors and MUST cause no persistence side effects.
- **FR-004**: Missing or invalid credentials MUST yield an authentication rejection; insufficient permissions MUST yield an authorization rejection, including failures without exceptions.
- **FR-005**: Authentication challenges, allowed-method and retry headers MUST survive normalization.
- **FR-006**: Unknown routes, unsupported methods, rate limits and other applicable client/server statuses MUST be normalized without requiring exceptions.
- **FR-007**: A response MUST be written at most once; responses already started or prohibited from carrying a body MUST not be rewritten.
- **FR-008**: Production responses MUST NOT reveal raw exceptions, tokens, credentials, connection strings or internal implementation details.
- **FR-009**: Sign-in MUST use an established external identity provider; PACE MUST NOT issue passwords or access tokens.
- **FR-010**: PACE MUST associate a stable local user identifier with a trusted external issuer and subject; repeated or concurrent registration MUST converge on one identity.
- **FR-011**: An authenticated user MUST be able to explicitly register a local identity with a display name and read their own registered identity; reads MUST NOT create users.
- **FR-012**: Disabled accounts MUST be denied protected local-user operations; unregistered identities MUST receive a distinct registration-required outcome.
- **FR-013**: Existing solution boundaries, public system information and operational health checks MUST remain functional. The approved contract change is `/health/ready` HTTP 503: it MUST return the shared Problem Details document with traceId and errorCode service_unavailable. Its route, anonymous access and healthy HTTP 200 payload MUST remain unchanged.
- **FR-014**: Every required failure category and relevant response header MUST have an automated integration acceptance scenario.

### Key Entities

- **Local user**: Stable PACE identifier, display name, enabled status and creation time.
- **External identity**: Trusted issuer and provider subject linked to a local user; never a password or token store.
- **Application error**: Transport-independent category, stable code and safe validation failures.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of the documented failure scenarios produce the expected category and a trace reference whenever a body is permitted.
- **SC-002**: Every protocol-header acceptance case preserves its required header values.
- **SC-003**: Zero production leakage fixtures expose their seeded sensitive strings in responses or captured application logs.
- **SC-004**: Twenty concurrent registrations of one external identity create exactly one local account and return one stable identifier.
- **SC-005**: Every invalid-input acceptance case leaves persisted user counts unchanged.
- **SC-006**: All existing foundation regression scenarios continue passing after updating the readiness HTTP 503 assertions to the approved shared error contract; readiness HTTP 200 and public liveness/system responses remain unchanged.

## Assumptions

- No SPEC-002 existed at planning time. This specification defines the minimum identity slice needed by the requested plan, not a full athlete-profile feature.
- External provider reference deployment is Keycloak; the API integration remains issuer/audience/discovery configurable.
- Registration accepts only displayName; email, account linking, deletion workflows, roles administration and profile editing are deferred.
- Flutter implementation, provider operation and production release are outside this planning deliverable; mobile protocol requirements are included.
- No implementation, migration execution or production configuration change is authorized by this planning phase.
