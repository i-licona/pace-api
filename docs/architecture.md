# Architecture Overview

PACE uses Clean Architecture with four production projects and three test projects. Identity, Athletes, Activities and Tracking contain implemented approved use cases; Statistics remains deferred.

```mermaid
graph TD
  Api["Pace.Api"] --> Application["Pace.Application"]
  Api --> Infrastructure["Pace.Infrastructure"]
  Infrastructure --> Application
  Infrastructure --> Domain["Pace.Domain"]
  Application --> Domain
  UnitTests["Pace.UnitTests"] -.-> Domain
  IntegrationTests["Pace.IntegrationTests"] -.-> Api
  ArchitectureTests["Pace.ArchitectureTests"] -.-> Domain
  ArchitectureTests -.-> Application
  ArchitectureTests -.-> Infrastructure
  ArchitectureTests -.-> Api
```

## Project Responsibilities

- **Pace.Domain** contains business concepts and invariants. It has no project or framework dependencies; the foundation adds only the immutable `DomainEvent` convention.
- **Pace.Application** owns use-case contracts, validation and orchestration. It references Domain only; no speculative handlers or mediator are introduced.
- **Pace.Infrastructure** implements external concerns such as EF Core, PostgreSQL, PostGIS, migrations and readiness probing. It references Application and Domain, never API.
- **Pace.Api** owns Minimal API endpoints, middleware, OpenAPI and dependency composition. It is the composition root and does not access DbContext from endpoints.
- **Pace.UnitTests** verifies Domain behavior without PostgreSQL.
- **Pace.IntegrationTests** exercises the API and PostgreSQL/PostGIS through Testcontainers.
- **Pace.ArchitectureTests** checks exact project-reference edges and forbidden compiled-type dependencies.

## Dependency Rules

The production project-reference graph is enforced by `tests/Pace.ArchitectureTests/ProjectReferenceRulesTests.cs`:

| Project | Allowed PACE references |
|---|---|
| `Pace.Domain` | None |
| `Pace.Application` | `Pace.Domain` |
| `Pace.Infrastructure` | `Pace.Application`, `Pace.Domain` |
| `Pace.Api` | `Pace.Application`, `Pace.Infrastructure` |

Test-only references are separate from the production graph. The architecture suite rejects EF Core, ASP.NET Core and Npgsql references from Domain, Application dependencies on outer layers, Infrastructure dependencies on API, and endpoint dependencies on `PaceDbContext`.

## Persistence and HTTP Boundaries

`PaceDbContext`, provider options, Fluent API mappings and migrations reside in Infrastructure. Transactions use EF Core's built-in DbContext behavior. Production startup never applies migrations automatically.

API endpoints return transport contracts and invoke application abstractions. Liveness is process-only; readiness probes PostgreSQL; system info is non-sensitive. Errors use RFC 9457 Problem Details with a trace identifier. OpenAPI is available only in Development by default.

## Module Evolution

Organize future use cases as vertical slices under their owning business capability. Introduce commands, queries, domain entities, repositories and cross-module contracts only when an approved use case needs them. Do not create empty module folders, generic repositories, or circular project references.

## Architecture Decisions

The project naming convention is recorded in [ADR-0001](adr/0001-pace-project-naming.md). See [ADR guidance](adr/README.md) for recording future decisions.


## SPEC-002 identity and central error boundary

Identity is now a concrete vertical slice: Domain User/ExternalIdentity, transport-free Application results/validators/handlers and ICurrentActor/IIdentityStore ports, EF identity schema in Infrastructure, and HTTP/JWT/error adapters in Api. No production project-reference edge changed; UnitTests additionally references Application for handler/validator tests.

ApiProblemResponder owns per-request Unclaimed/Writing/Completed/Failed state and delegates serialization exclusively to IProblemDetailsService and ApiProblemDetailsWriter. GlobalExceptionHandler covers thrown errors; status pages cover unwritten ordinary statuses. Authorization delegates to the framework Challenge/Forbid before writing, retaining WWW-Authenticate; rate-limit rejection preserves Retry-After, and routing retains Allow. Failed/started/aborted output is not serialized twice. Logs retain safe type/code/correlation without raw exceptions, SQL or tokens; telemetry strips query and database statement tags.

Readiness 503 intentionally changes from the old health JSON body to service_unavailable Problem Details. Its healthy 200 payload, route and anonymous access are unchanged. The explicit readiness adapter uses the responder before any body is written.

JWT Bearer validates standard discovery/JWKS trust plus the configured access-token profile and native client allowlist. Scope policies produce 403 after successful authentication; failed trust produces 401. Provider logout does not instantly revoke cached, unexpired JWTs. Disabled local identities are denied their identity operations; future business endpoints must add their own local-state/ownership checks.

Registration uses operation-local context/factory and READ COMMITTED transaction with one SaveChanges and commit. Only the named issuer/subject uniqueness violation triggers rollback and one fresh-context reread. Queries are read-only; no generic repository, custom passwords or implicit startup migrations are introduced. Proposed ADR-0002/0003 remain visible for maintainer review.

## SPEC-003 private athlete profiles

Athletes now owns its aggregate, value objects and three use cases. `ICurrentIdentityResolver` belongs to Application.Identity and composes `ICurrentActor` with `IIdentityStore.FindAsync`; all Athlete handlers resolve the active local owner before business work. They never read claims, register identities or query Identity tables. The `athletes.self` policy requires the existing validated user token, without Identity endpoint scopes. Disabled users receive403 and unregistered users409.

`IAthleteRepository` exposes only owner lookup, canonical-name availability, create and conditional save. Infrastructure uses the existing context factory and operation-local contexts. Its only business set is Athletes; the restricted FK to Identity is mapping metadata. Unique owner/username indexes decide races. Known insert23505 failures dispose the failed context and recheck the owner before classifying the name conflict; all unknown constraints remain unexpected faults.

API-local presence converters reject duplicate/unknown fields and wrong JSON types, then map omitted/null/value states into plain `FieldChange<T>` contracts. FluentValidation reports safe semantic422 errors; Domain validates the complete candidate before mutation. Encoded decimal scale greater than2 is rejected without rounding in both Domain and PostgreSQL unconstrained numeric checks.

Success responses contain eight explicit public fields, ETag and no-store; owner/version are excluded from JSON. POST201 points to `/api/v1/athletes/me`; GET never writes. PATCH requires one exact strong quoted `athlete-<lowercase Guid N>` revision. Missing428, unsupported/malformed400, weak/nonmatching412. Changed saves compare the original version atomically; no-op performs a short owner+version `SELECT FOR UPDATE` transaction without UPDATE. No replay, implicit retry, public lookup or history is added.

All failures continue through the central Problem Details service/writer. Athlete `validation_error`422 is additive; Identity `validation_failed`400 remains. Database queries/payloads, measurements and provider tokens stay out of logs/traces. See [ADR-0004](adr/0004-athlete-profile-consistency.md) for the proposed architectural decision and its actual review status.

## SPEC-004 running activities

Application.Athletes.CurrentAthleteResolver composes the existing Identity resolver and Athlete repository and exposes only trusted IdentityId/AthleteId. Activities consumes that public contract; no handler calls another handler, inspects claims or queries another module's sets. The four-project graph and all package pins remain unchanged.

Domain owns the five states, explicit lifecycle operations, exact accumulated pause microseconds and complete-candidate validation. The root contains only current open-pause scalars; one root-row snapshot supplies mutation state, avoiding inconsistent root/child reads and unbounded audit hydration. Operations advance sequence and random Guid Version once; reads/replays do not. No Processing completion implementation or event bus/worker was added.

The concrete Activities repository owns one READ COMMITTED transaction and one SaveChanges for root, interval effects and immutable accepted receipt. PostgreSQL partial uniqueness enforces one InProgress/Paused row per athlete across instances; Processing is pending history and does not occupy the active slot. HasActiveAsync uses the same two-state predicate. The physical ux_running_activities_nonterminal_athlete name is retained as a legacy identifier for exact race classification. The additive20261203205842_AllowMultipleProcessingActivities migration narrows only that predicate; previous migrations and accepted facts remain unchanged. Identity+operation and activity+sequence are separate unique scopes. Original Version protects changed updates; named pause/sequence/Version save races all recover the scoped receipt first in a new context after disposal. Equal tuple replays, changed tuple conflicts, otherwise a known save race conflicts; unknown constraints fail closed. No execution strategy retries or reload-and-reapply.

Activity mutation DTOs use strict local binding and safe FluentValidation. A shared typed coordinator handles common eligibility/receipt sequencing behind five named commands/handlers; validators are consolidated rather than repeated. API alone owns statuses/replay headers and delegates errors to the existing central writer. Version stays internal because live duration JSON changes without a revision change; no incorrect strong ETag is emitted.

History uses owner-filtered PostgreSQL tuple keysets and at most limit+1 roots; no N+1 journal/closed-pause reads. A plain Application cursor port is implemented in Api with a framework standalone Data Protection provider and lazy validated options. Purpose/application discriminator and owner/filter binding isolate tokens. Shared persisted keys are encrypted with the active certificate and decrypted using active plus configured prior certificates; earlier decryption certificates may be expired. See ADR-0005 (Proposed) and activity-synchronization.md.

## GPS tracking

Tracking owns immutable GPS facts, batch membership/receipts, upload progress and explicit manifest completion. Its approved public Activities port acquires owned access in the same physical write transaction; Tracking never updates Activity or queries its private model. Read-only REPEATABLE READ responses use one snapshot. Domain/Application contain no HTTP, EF, JSON or NTS types; geometry remains in Infrastructure. See [GPS synchronization](tracking-synchronization.md) and [ADR0006](adr/0006-tracking-ingestion-consistency.md).
