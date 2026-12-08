# PACE Backend Constitution

**Project:** PACE — I'm Talking About Running  
**Version:** 1.1.0  
**Ratified:** 2026-11-04  
**Last Amended:** 2026-11-04  
**Status:** Active  
**Architecture:** Clean Architecture  
**Development Methodology:** Specification-Driven Development (SDD)

---

## Mission

PACE is a mobile-first running platform focused on recording, tracking, analyzing, and managing athletic activities.

The backend must provide a reliable, maintainable, secure, and scalable foundation for the application.

The primary product capabilities are:

- Athlete identity and authentication.
- Athlete profile management.
- Running activity lifecycle management.
- GPS tracking and offline synchronization.
- Route processing and geospatial calculations.
- Running statistics and performance analysis.
- Future social interaction between athletes.

The system MUST prioritize correctness, mintainability, testability, and operational simplicity over premature optimization.

All technical decisions MUST support the long-term evolution of PACE.

---

# Core Principles

## I. Clean Architecture — NON-NEGOTIABLE

PACE MUST implement Clean Architecture with strict separation of responsibilities.

The solution MUST contain four independent production projects:

1. `Pace.Domain`
2. `Pace.Application`
3. `Pace.Infrastructure`
4. `Pace.Api`

Each project MUST have its own `.csproj` file.

### Dependency Rules

The following dependencies are permitted:

```text
Pace.Api
    |
    +----> Pace.Application
    |
    +----> Pace.Infrastructure
                  |
                  +----> Pace.Application
                  |
                  +----> Pace.Domain

Pace.Application
    |
    +----> Pace.Domain

Pace.Domain
    |
    +----> No other PACE project
```

The following rules are mandatory:

- Domain MUST NOT reference Application, Infrastructure, or Api.
- Application MUST NOT reference Infrastructure or Api.
- Infrastructure MUST NOT reference Api.
- Api MUST act as the application composition root.
- Dependencies MUST point toward the inner architectural layers.
- Dependency inversion MUST be applied when inner layers require external functionality.
- Business logic MUST NOT depend on infrastructure frameworks.

Any violation MUST cause automated architecture tests to fail.

### Domain Layer

`Pace.Domain` MUST contain business concepts, invariants, and domain behavior.

It MAY contain:

- Entities.
- Aggregate Roots.
- Value Objects.
- Domain Events.
- Domain Services.
- Domain Exceptions.
- Domain-specific abstractions.

Domain MUST NOT reference:

- Entity Framework Core.
- ASP.NET Core.
- PostgreSQL libraries.
- HTTP-specific types.
- Infrastructure implementations.
- External service SDKs.

### Application Layer

`Pace.Application` MUST implement application use cases.

It MAY contain:

- Commands.
- Queries.
- Handlers.
- Application DTOs.
- Validators.
- Application service interfaces.
- Persistence abstractions.
- Application-level results.

Application MUST orchestrate domain behavior without implementing infrastructure details.

### Infrastructure Layer

`Pace.Infrastructure` MUST implement external technical capabilities required by the application.

It MAY contain:

- Entity Framework Core.
- Database contexts.
- Entity configurations.
- Persistence implementations.
- Database migrations.
- Identity provider integrations.
- External service clients.
- Messaging implementations.
- Infrastructure dependency injection.

Infrastructure MUST NOT become the owner of business rules.

### Presentation Layer

`Pace.Api` MUST handle HTTP communication.

It MUST contain:

- Minimal API endpoints.
- HTTP request and response contracts.
- Endpoint registration.
- Middleware.
- HTTP-specific validation integration.
- Authentication and authorization configuration.
- OpenAPI configuration.
- Dependency injection composition.

Endpoints MUST NOT implement business rules or access persistence directly.

---

## II. Domain-Driven Design

PACE MUST use Domain-Driven Design principles for business modeling.

### Entities

Entities MUST have a stable identity.

Business behavior SHOULD be encapsulated within entities when it belongs to them.

Entities MUST protect their invariants.

### Aggregate Roots

Aggregate Roots MUST define transactional consistency boundaries.

External operations MUST respect aggregate invariants.

Aggregates SHOULD remain small and focused.

Large object graphs MUST NOT be introduced without business justification.

### Value Objects

Value Objects MUST:

- Be immutable.
- Have value-based equality.
- Validate their invariants.
- Be independent of infrastructure.

Relevant future concepts include:

- Distance.
- Duration.
- Running Pace.
- Geographic Coordinates.
- Elevation.

These types MUST NOT be implemented before they are required by an approved feature.

### Domain Events

Domain Events MUST represent business facts that have already occurred.

Events MUST be immutable.

Domain Events MUST NOT depend on messaging infrastructure.

Event names SHOULD use past-tense business terminology.

### Bounded Contexts

PACE MUST organize its business capabilities into logical bounded contexts.

Initial bounded contexts:

- Identity.
- Athletes.
- Activities.
- Tracking.
- Statistics.

Future bounded contexts MAY include:

- Social.
- Challenges.
- Notifications.

Bounded contexts MUST have explicit responsibilities.

Business ownership MUST NOT be duplicated unnecessarily between contexts.

---

## III. CQRS and Vertical Slice Architecture

PACE MUST organize application use cases using Vertical Slice Architecture.

Each use case MUST have a clearly defined responsibility.

Commands and Queries MUST follow CQRS conventions.

### Commands

Commands MUST represent operations that intend to modify application state.

A command MUST:

- Express a specific use case.
- Have a clearly defined input contract.
- Validate input.
- Enforce authorization where required.
- Invoke domain behavior.
- Persist changes through abstractions.
- Return an explicit application result.

### Queries

Queries MUST represent read operations.

Queries MUST NOT intentionally modify business state.

Queries MAY use optimized read models.

### Handlers

Handlers MUST:

- Have a single primary responsibility.
- Depend on abstractions.
- Remain independent of HTTP.
- Avoid direct dependencies on Infrastructure.
- Avoid unnecessary coupling with other handlers.

### Mediator Pattern

A mediator library is OPTIONAL.

MediatR MUST NOT be introduced without a documented reason.

The architecture MUST remain valid without a mediator library.

### Validation

FluentValidation SHOULD be used for application input validation.

Domain invariants MUST remain inside Domain.

Input validation MUST NOT replace domain validation.

### Mapping

Explicit mapping is preferred for simple contracts.

AutoMapper MUST NOT be introduced without demonstrated value.

---

## IV. SOLID, Simplicity, and Code Quality

All implementation MUST follow SOLID principles where applicable.

### Single Responsibility

Classes and modules MUST have focused responsibilities.

### Open/Closed

Extensibility SHOULD be achieved through composition and well-defined abstractions.

### Liskov Substitution

Implementations MUST respect the behavioral contracts of their abstractions.

### Interface Segregation

Interfaces MUST remain small and focused.

### Dependency Inversion

High-level policies MUST NOT depend on low-level implementation details.

### Engineering Standards

- C# nullable reference types MUST be enabled.
- Asynchronous I/O MUST use async/await.
- CancellationToken MUST be propagated where applicable.
- Public contracts MUST use descriptive names.
- Dead code MUST NOT remain in the repository.
- Duplicated business logic MUST be avoided.
- Exception handling MUST be explicit and consistent.
- Code MUST remain readable without unnecessary comments.
- Comments SHOULD explain intent rather than restate code.
- Production build warnings MUST be addressed.
- Compiler warnings MUST be treated as errors in CI.

### Prohibited Practices

The following practices are prohibited unless explicitly justified through an ADR:

- Generic Repository patterns without concrete business value.
- God classes.
- Business logic inside API endpoints.
- Direct DbContext access from business endpoints.
- Circular dependencies.
- Service Locator.
- Unnecessary abstract base classes.
- Speculative interfaces.
- Premature distributed architectures.
- Unnecessary dependencies.
- Excessive use of reflection.
- Swallowing exceptions without handling or logging.

---

## V. Persistence and Data Integrity

PostgreSQL MUST be the primary relational database.

PostGIS MUST be used for geospatial functionality when required.

Entity Framework Core MUST be the default persistence technology.

Dapper MAY be introduced for specialized read operations when justified.

### Persistence Rules

- DbContext implementations MUST reside in Infrastructure.
- Entity mappings MUST use Fluent API.
- Domain entities MUST NOT contain ORM-specific attributes.
- Database migrations MUST be version-controlled.
- Persistence models MUST respect domain boundaries.
- Transactions MUST preserve aggregate consistency.
- Database operations MUST support cancellation where appropriate.
- UTC MUST be used for persisted timestamps.

### Repositories

Repositories MUST represent meaningful persistence abstractions.

A repository SHOULD be associated with an Aggregate Root when required.

Application handlers MUST NOT depend on concrete repositories.

Generic repositories MUST NOT be created by default.

### Unit of Work

EF Core DbContext MAY serve as the Unit of Work.

Additional Unit of Work abstractions MUST NOT duplicate EF Core functionality without providing demonstrable value.

### Database Ownership

Each bounded context MUST have defined ownership of its data.

Cross-context database access MUST NOT bypass approved application contracts.

Database changes MUST be implemented through migrations.

Production migrations MUST be controlled and must not execute automatically at every application startup.

---

## VI. API Design and Contracts

PACE MUST use ASP.NET Core Minimal APIs.

Public business endpoints MUST use API versioning.

Initial prefix:

`/api/v1`

### REST Principles

- HTTP methods MUST reflect operation semantics.
- Resources MUST use consistent naming.
- HTTP status codes MUST represent outcomes accurately.
- Response contracts MUST NOT expose persistence entities.
- Public contracts MUST be documented through OpenAPI.
- Unbounded collections MUST support pagination.
- Breaking changes MUST be managed through explicit API versioning.

### Error Handling

All HTTP errors MUST use RFC 9457 Problem Details when an error response body is appropriate.

Unexpected errors MUST NOT expose sensitive implementation details.

Application errors MUST be mapped consistently to HTTP responses.

Domain errors MUST remain independent of HTTP.

### Input Validation

Request validation MUST occur at the application boundary.

Malformed requests MUST produce predictable error responses.

### Idempotency

Operations that may be retried by mobile clients MUST support idempotency when duplicate execution would cause incorrect state.

Idempotency guarantees MUST be documented per operation.

---

## VII. Offline-First and GPS Integrity

PACE MUST support a mobile client capable of recording running activities without continuous network connectivity.

The backend MUST support eventual synchronization of activities and GPS data.

### Offline Requirements

- Running activities MUST NOT require uninterrupted connectivity.
- Client-generated identifiers MUST be supported where required.
- Retryable write operations MUST prevent unintended duplicates.
- Synchronization MUST tolerate delayed requests.
- Synchronization MUST tolerate out-of-order batches.
- The backend MUST define clear conflict-resolution rules.

### GPS Requirements

GPS points MUST retain enough information to reconstruct a running route.

The system MUST support:

- Timestamped coordinates.
- Ordered point sequences.
- Accuracy metadata.
- Batch synchronization.
- Duplicate detection.
- Data validation.

The backend MUST NOT assume that GPS measurements are always accurate.

Distance calculations MUST account for GPS noise and invalid readings.

Route processing MUST be independently testable.

GPS ingestion and route processing MAY be separated internally when their responsibilities differ.

---

## VIII. Security and Privacy by Design

Security MUST be considered during specification, design, implementation, and verification.

### Authentication

PACE MUST use established OAuth 2.0 and OpenID Connect practices.

Protected APIs MUST validate tokens correctly.

The application SHOULD integrate with a trusted identity provider rather than implement custom password management.

### Authorization

Authentication MUST NOT be treated as sufficient authorization.

Users MUST only access resources they are authorized to use.

Resource ownership MUST be verified for private running activities.

### Secrets

- Secrets MUST NOT be committed to Git.
- Credentials MUST NOT be hardcoded.
- Production secrets MUST use secure configuration providers.
- Authentication tokens MUST NOT be logged.

### Location Privacy

GPS routes MUST be private by default.

Precise location data MUST be treated as sensitive personal information.

The system MUST NOT publish routes without explicit authorization.

Future sharing functionality MUST provide privacy controls.

### Data Protection

The system MUST support secure transport and appropriate encryption at rest.

Personal data retention and deletion requirements MUST be established before production release.

Security-sensitive changes MUST include appropriate tests.

---

## IX. Asynchronous Processing and Reliability

Long-running operations SHOULD be processed asynchronously when synchronous execution would negatively affect reliability or user experience.

### Event Processing

Domain Events MUST remain independent of transport technology.

Reliable asynchronous processing MUST use durable delivery mechanisms where losing work would affect correctness.

The Transactional Outbox pattern SHOULD be considered when a database transaction must reliably trigger subsequent processing.

### Idempotency

Asynchronous handlers MUST tolerate duplicate execution when the underlying delivery mechanism provides at-least-once delivery.

### Failure Handling

Background operations MUST define:

- Retry behavior.
- Failure logging.
- Idempotency guarantees.
- Recovery procedures.
- Processing status.

### Distributed Infrastructure

Kafka, RabbitMQ, and other distributed brokers MUST NOT be introduced without documented requirements.

Microservices MUST NOT be introduced during the initial MVP.

---

## X. Observability and Operational Excellence

PACE MUST provide sufficient observability to diagnose functional and operational problems.

### Logging

Structured logging MUST be used.

Logs MUST include correlation context where appropriate.

Sensitive data MUST NOT be logged.

### Metrics

OpenTelemetry MUST be used to instrument relevant application behavior.

Metrics SHOULD include:

- HTTP request duration.
- HTTP error rates.
- Database connectivity.
- Request throughput.
- Background processing failures.
- GPS synchronization failures when implemented.

### Tracing

Tracing MUST allow relevant application operations to be correlated.

### Health Checks

The API MUST expose:

`GET /health/live`

`GET /health/ready`

Liveness MUST NOT depend on external infrastructure.

Readiness MUST verify required service dependencies.

### Deployment

Docker MUST be the standard containerization mechanism.

Docker Compose MUST support local development.

The initial architecture MUST NOT require Kubernetes.

---

## XI. Automated Testing and Quality Gates

Automated testing is mandatory.

The repository MUST contain:

- `Pace.UnitTests`
- `Pace.IntegrationTests`
- `Pace.ArchitectureTests`

### Unit Tests

Unit tests MUST verify domain behavior without requiring a database.

Critical domain invariants MUST have explicit test coverage.

### Integration Tests

Integration tests MUST verify behavior against real infrastructure when persistence semantics are relevant.

PostgreSQL integration tests SHOULD use Testcontainers.

In-memory providers MUST NOT replace PostgreSQL when validating database-specific behavior.

### Architecture Tests

Architecture tests MUST verify:

1. Domain independence.
2. Application independence from Infrastructure.
3. Infrastructure independence from Presentation.
4. No forbidden circular dependencies.
5. Approved project references.
6. Separation of business logic from HTTP endpoints.
7. Compliance with defined architectural boundaries.

### Test Quality

Tests MUST validate observable behavior.

Placeholder tests that always succeed are prohibited.

Mocks SHOULD be used only where they improve test isolation.

### Continuous Integration

The CI pipeline MUST execute:

- Dependency restore.
- Compilation.
- Unit tests.
- Integration tests.
- Architecture tests.

A feature MUST NOT be considered complete while mandatory quality gates fail.

---

## XII. Specification-Driven Development

PACE MUST follow Specification-Driven Development.

Each significant feature MUST be defined through a specification before implementation.

### Specification Requirements

Every feature specification MUST define:

- Objective.
- Business context.
- Scope.
- Functional requirements.
- Non-functional requirements.
- User stories.
- Acceptance criteria.
- Edge cases.
- Dependencies.
- Success criteria.

### Planning

Technical implementation MUST follow an approved specification.

Implementation plans MUST comply with this constitution.

### Tasks

Implementation tasks MUST be derived from the technical plan.

Tasks MUST have clear completion conditions.

### Implementation

The implementation MUST NOT silently expand feature scope.

Architectural deviations MUST be documented and reviewed.

Generated code MUST be treated as production code and reviewed accordingly.

### Verification

Feature completion MUST be verified against its specification.

A successful build alone MUST NOT be considered sufficient evidence of compliance.

---

## XIII. Technology Governance

The approved initial backend technology stack is:

| Concern | Technology |
|---|---|
| Language | C# |
| Runtime | .NET 10 LTS |
| API | ASP.NET Core Minimal APIs |
| Architecture | Clean Architecture |
| Domain modeling | DDD |
| Application organization | CQRS + Vertical Slices |
| Persistence | Entity Framework Core |
| Database | PostgreSQL |
| Geospatial | PostGIS / NetTopologySuite |
| Specialized queries | Dapper, when justified |
| Validation | FluentValidation |
| API documentation | OpenAPI |
| Observability | OpenTelemetry |
| Containerization | Docker |
| Local orchestration | Docker Compose |
| Unit testing | xUnit |
| Integration testing | Testcontainers |
| CI/CD | GitHub Actions |

New dependencies MUST be evaluated for:

- Technical necessity.
- Compatibility.
- Maintenance status.
- Security.
- Operational complexity.
- Long-term sustainability.

Technology adoption MUST NOT be based solely on popularity or architectural fashion.

---

## XIV. Documentation and Architecture Decisions

The repository MUST contain documentation for:

- Architecture.
- Project setup.
- Module responsibilities.
- Dependency rules.
- Environment configuration.
- Database migrations.
- Testing.
- Deployment.

### Architecture Decision Records

Significant architectural decisions MUST be documented as ADRs.

An ADR MUST contain:

1. Context.
2. Decision.
3. Alternatives considered.
4. Consequences.
5. Status.

Changes affecting architectural layers, persistence strategy, authentication, or deployment topology MUST be supported by an ADR.

---

## XV. Definition of Done

A feature is complete only when all applicable conditions are satisfied:

## XVI. Centralized Error Handling Principle

All PACE API errors MUST follow the RFC 7807-compatible Problem Details contract. Exception handling MUST be centralized using ASP.NET Core's exception handling infrastructure. Authentication, authorization, validation, and other expected HTTP failures MUST use the same response contract, even when no exception is thrown. Domain and Application layers MUST remain independent of HTTP error representations.


1. The implementation satisfies the approved specification.
2. All acceptance criteria are met.
3. The solution compiles successfully.
4. Required automated tests pass.
5. Architecture tests pass.
6. Domain invariants remain protected.
7. API contracts are documented.
8. Relevant database migrations are included.
9. Security requirements are satisfied.
10. No sensitive information is exposed.
11. Observability is implemented where relevant.
12. Documentation is updated.
13. Docker-based development remains functional.
14. No unauthorized architectural dependencies are introduced.
15. No unresolved critical defects remain.

---

# Governance

## Constitutional Authority

This constitution is the highest-level technical governance document for the PACE backend.

All specifications, technical plans, implementation tasks, and code MUST comply with it.

When a conflict exists, the constitution takes precedence unless it is formally amended.

## Amendment Procedure

Amendments MUST:

1. Identify the principle being changed.
2. Explain the reason for the change.
3. Describe the architectural impact.
4. Identify affected specifications.
5. Update relevant ADRs.
6. Update the constitution version.
7. Be reviewed before implementation.

## Versioning

The constitution MUST follow Semantic Versioning.

**MAJOR:** Incompatible changes to architectural principles or governance.

**MINOR:** Introduction of new principles or materially expanded requirements.

**PATCH:** Clarifications that do not alter existing architectural obligations.

## Compliance Review

Every implementation plan MUST include a constitution compliance review.

Every significant feature MUST be checked against applicable constitutional principles before implementation.

Architecture tests MUST enforce technically verifiable constraints.

Non-automatable constraints MUST be verified through code review and acceptance criteria.

## Final Principle

PACE MUST favor a simple, explicit, testable, and maintainable architecture.

The system MUST evolve based on actual business and operational requirements.

**Complexity must be justified by demonstrated value, not introduced in anticipation of hypothetical scale.**

---

## Amendment 1.1.0 — Project Naming

- **Date:** 2026-11-04
- **Change:** Rename the four required production projects from `LL.Pace.*` to `Pace.*`.
- **Reason:** Align the constitutional project names with the approved SPEC-001 implementation request.
- **Impact:** Solution project names and references, architecture tests, documentation, and SPEC-001 planning artifacts must use `Pace.*` consistently.
- **Alternatives considered:** Retain `LL.Pace.*` and change SPEC-001; rejected to preserve the explicitly approved project structure.
- **Status:** Approved.

**Constitution Version:** 1.1.0
**Ratified:** 2026-11-04  
**Last Amended:** 2026-11-04