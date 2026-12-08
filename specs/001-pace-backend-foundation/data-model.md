# Data Model: PACE Backend Foundation

**Date**: 2026-11-04  
**Scope**: Foundation contracts only. This feature introduces no persisted business aggregate or business table.

## Domain Model

### DomainEvent

- **Purpose**: Immutable base record for a business fact that occurred, as required by the domain conventions.
- **Fields**: `EventId` (`Guid`), `OccurredAtUtc` (`DateTimeOffset`, UTC).
- **Invariants**: Both fields are constructor-supplied and get-only; derived event records add only immutable business facts. No event bus, dispatch, persistence, or concrete event is introduced here.
- **Persistence**: None.

No entity, aggregate root, or value object is instantiated in the foundation. Their future conventions are documented: entities have stable identity and protect invariants; aggregate roots define transaction consistency boundaries; value objects are immutable and compare by value. No base types are created until a real domain use case needs them.

## HTTP Contracts

### SystemInfo

- **Purpose**: Non-sensitive identity and running status of the API.
- **Fields**: `application` (constant `PACE`), `version` (constant `1.0.0` for this release), `status` (`Running`).
- **Validation**: No caller-controlled fields.
- **Persistence**: None.

### HealthStatus

- **Purpose**: Report process liveness or database readiness.
- **Fields**: `status` (`Healthy` or `Unhealthy`). The readiness response contains no connection string, host, user, exception, or database detail.
- **Liveness**: `Healthy` and HTTP 200 while the process can respond; it does not depend on PostgreSQL.
- **Readiness**: `Healthy` and HTTP 200 when PostgreSQL accepts a connection; otherwise `Unhealthy` and HTTP 503. PostGIS installation is verified by integration tests, not by readiness.
- **Persistence**: None.

### ProblemDetails

- **Purpose**: Stable, safe HTTP error representation compliant with RFC 9457.
- **Fields**: Standard `type`, `title`, `status`, optional sanitized `detail`, and `instance`; optional `traceId` extension for correlation.
- **Invariants**: `status` matches HTTP response status. Production responses omit stack traces, SQL, connection strings, credentials, and internal exception messages.
- **Persistence**: None.

## Configuration and Operational State

### Database connection configuration

- **Purpose**: Supply the API and test host with PostgreSQL connection details from environment/configuration providers.
- **Fields**: Host, port, database, username, and password in local Compose configuration; the application consumes a standard .NET connection-string setting.
- **Invariants**: No real secret is committed in `.env.example`; the password is not logged or returned over HTTP.
- **Persistence**: Runtime configuration only.

### EF migration history

- **Purpose**: Track the initial schema baseline and future approved schema changes.
- **Fields**: EF migration identifier and product version, managed by EF Core's migration history table.
- **Invariants**: Production migrations are applied explicitly by an operator/deployment step, never automatically during API startup.
- **Initial state**: One versioned baseline migration enables PostGIS; no business tables or seeded business data.

## Relationships and State Transitions

- `SystemInfo` is independent of database health.
- `HealthStatus` is calculated from process liveness or the PostgreSQL connectivity check; it is not stored.
- `ProblemDetails.traceId` correlates with the request's activity/trace context when available.
- `DomainEvent` has no dispatch or persistence lifecycle in this increment.
- Migration history advances only when an explicit migration operation succeeds.
