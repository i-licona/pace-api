# Implementation Plan: PACE Backend Foundation

**Branch**: `001-pace-backend-foundation` | **Date**: 2026-11-04 | **Spec**: [spec.md](spec.md)

**Input**: SPEC-001 and the approved implementation constraints in the planning request.

## Summary

Deliver an executable .NET 10 Minimal API foundation with four isolated production layers, three test projects, PostgreSQL/PostGIS persistence infrastructure, explicit migrations, standardized HTTP diagnostics, OpenTelemetry, Docker Compose, CI, and reproducible documentation. There are no business use cases, business endpoints, persisted domain aggregates, or GPS models in this increment.

The requested `Pace.*` project naming is now consistent with constitution version 1.1.0 and [ADR-0001](../../docs/adr/0001-pace-project-naming.md). Package compatibility choices are recorded in [research.md](research.md).

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`)

**Primary Dependencies**: ASP.NET Core Minimal APIs; EF Core 10; Npgsql 10; NetTopologySuite; FluentValidation; OpenTelemetry; xUnit v3; Testcontainers; NetArchTest.Rules.

**Storage**: PostgreSQL 18 with PostGIS 3.6; named Compose volume; EF migration history only, with no business tables.

**Testing**: xUnit v3 with Microsoft Testing Platform on .NET 10 (`dotnet test --solution Pace.sln`); Testcontainers PostgreSQL/PostGIS integration tests; NetArchTest.Rules and explicit project-file checks.

**Target Platform**: Linux containers and macOS with Docker Desktop. The selected official PostGIS image is amd64; Apple Silicon uses Docker Desktop amd64 emulation.

**Project Type**: Layered HTTP web service and three test projects.

**Performance Goals**: No throughput, latency, or concurrency SLO is specified for this bootstrap increment. Verify correctness and health behavior; do not claim capacity targets.

**Constraints**: Strict project-reference graph; .NET 10 and stable compatible packages; no secrets committed; no automatic production migrations; no production telemetry collector in Compose; no business feature implementation.

**Scale/Scope**: Four production projects, three test projects, three HTTP endpoints, one PostgreSQL/PostGIS service, one migration baseline, and no business data model.

## Constitution Check

*Gate before Phase 0: PASS after the approved 1.1.0 amendment. Rechecked after Phase 1: PASS.*

- **Naming and layer count**: Four production projects use the now-ratified `Pace.*` names; the three test projects remain outside the production dependency graph.
- **Dependency direction**: Application -> Domain; Infrastructure -> Application and Domain; API -> Application and Infrastructure; Domain -> no PACE project; Infrastructure -> no API; API is the composition root.
- **Domain independence**: No EF Core, ASP.NET Core, PostgreSQL, HTTP, or external SDK dependency in Domain.
- **Business logic ownership**: No business endpoints, entities, CRUD, GPS processing, or speculative repositories. Endpoint handlers remain transport-only.
- **Persistence**: EF Core/Npgsql/PostGIS in Infrastructure; Fluent mappings; migrations are explicit; DbContext transaction behavior is sufficient; no generic repository or extra Unit of Work.
- **API and security**: Minimal APIs, `/api/v1` system route, RFC 9457 Problem Details, production OpenAPI disabled by default, external connection configuration, and no sensitive diagnostic output.
- **Testing and CI**: Unit tests do not require PostgreSQL; integration tests use real PostgreSQL/PostGIS through Testcontainers; architecture checks enforce compile-time references and type dependencies; CI executes restore/build/test.
- **Observability and deployment**: Structured framework logging, request trace correlation, OpenTelemetry instruments, Docker/Compose, and no Kubernetes or broker.
- **Governance**: Project naming amendment is recorded in the constitution and [ADR-0001](../../docs/adr/0001-pace-project-naming.md). No remaining constitutional deviation is proposed.

## Architecture and Project References

```mermaid
graph TD
  Api["Pace.Api"] --> Application["Pace.Application"]
  Api --> Infrastructure["Pace.Infrastructure"]
  Infrastructure --> Application
  Infrastructure --> Domain["Pace.Domain"]
  Application --> Domain
  UnitTests["Pace.UnitTests"] -. domain tests .-> Domain
  IntegrationTests["Pace.IntegrationTests"] -. host and HTTP tests .-> Api
  ArchitectureTests["Pace.ArchitectureTests"] -. inspect .-> Domain
  ArchitectureTests -. inspect .-> Application
  ArchitectureTests -. inspect .-> Infrastructure
  ArchitectureTests -. inspect .-> Api
```

The dotted test references are test-only and do not alter the production graph. `Pace.IntegrationTests` also references `Npgsql` directly for a real `PostGIS_Full_Version()` assertion. `Pace.ArchitectureTests` checks both `.csproj` references and compiled type dependencies; its references to all production assemblies are intentional.

## Project Structure

### Documentation (this feature)

```text
specs/001-pace-backend-foundation/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── openapi.yaml
└── tasks.md                 # generated by /speckit-tasks, not this command
```

### Source Code (repository root)

```text
Pace.sln
Directory.Build.props
Directory.Packages.props
.config/dotnet-tools.json
src/
├── Pace.Domain/
│   └── Events/DomainEvent.cs
├── Pace.Application/
│   └── DependencyInjection.cs
├── Pace.Infrastructure/
│   ├── DependencyInjection.cs
│   └── Persistence/
│       ├── PaceDbContext.cs
│       ├── Configurations/
│       └── Migrations/
└── Pace.Api/
    ├── Endpoints/
    ├── ErrorHandling/
    ├── Observability/
    └── Program.cs
tests/
├── Pace.UnitTests/
├── Pace.IntegrationTests/
└── Pace.ArchitectureTests/
  └── [each directory has its own .csproj]
Dockerfile
docker-compose.yml
.env.example
.github/workflows/ci.yml
README.md
docs/
└── adr/
    └── 0001-pace-project-naming.md
```

Do not create empty capability folders or placeholder feature files. Future Identity, Athletes, Activities, Tracking, and Statistics slices are added when an approved use case exists.

**Structure Decision**: Use `src/` and `tests/` around a traditional `Pace.sln`. Centralize target framework, nullable and warning policy in `Directory.Build.props`; centralize NuGet pins in `Directory.Packages.props`. Keep migrations, DbContext, provider configuration, and concrete health dependency checks in Infrastructure. Keep route mapping, exception handling, validation integration, OpenAPI and telemetry composition in API.

### Project Reference Matrix

| Project | PACE project references | Purpose |
|---|---|---|
| `Pace.Domain` | None | Immutable domain-event abstraction and domain conventions only |
| `Pace.Application` | `Pace.Domain` | FluentValidation registration and future use-case boundary; no speculative handlers |
| `Pace.Infrastructure` | `Pace.Application`, `Pace.Domain` | EF/Npgsql/PostGIS, DbContext, migration, persistence health check, DI |
| `Pace.Api` | `Pace.Application`, `Pace.Infrastructure` | HTTP endpoints and application composition root |
| `Pace.UnitTests` | `Pace.Domain` | Domain-event value/immutability convention tests without Docker |
| `Pace.IntegrationTests` | `Pace.Api` | WebApplicationFactory, Testcontainers and database contract tests |
| `Pace.ArchitectureTests` | All four production projects | Enforce allowed and forbidden project/type dependencies |

## Design Decisions

- **Domain**: Implement one abstract immutable `DomainEvent` record with event identity and UTC occurrence time, as required by the domain-event convention. Do not add a base Entity, AggregateRoot, ValueObject, business exception hierarchy, or sample business entity without a real consumer; document their conventions for future slices.
- **Application**: Keep the layer free of MediatR and persistence implementations. Register FluentValidation validators by assembly and provide the request validation integration point, but add no commands, queries, DTOs or validators without a use case.
- **Infrastructure**: Register `PaceDbContext` via `AddInfrastructure(configuration)`, configure Npgsql with NetTopologySuite through Fluent API, and expose an EF connectivity health check. Use EF Core's built-in transaction handling.
- **Migration baseline**: Add one versioned baseline migration that enables PostGIS but creates no business tables, plus a design-time creation path in Infrastructure. Future migrations arise only with persistent aggregates. Never call `Database.Migrate()` during production startup.
- **Readiness**: `/health/ready` tests PostgreSQL connectivity and reports 503 on failure. Liveness does not query any dependency. PostGIS availability is asserted independently by integration tests; readiness does not claim spatial extension health.
- **Errors and validation**: Register Problem Details and a global exception handler. Use status-code pages so an unknown route returns `application/problem+json`; do not add a public throw-test route. A Minimal API endpoint filter resolves any request validator and returns a validation Problem Details response before a future handler executes.
- **System information**: Return the contract's fixed `application`, `version`, and `status` fields. Set assembly/package version to `1.0.0` so this response is not inferred from a commit-suffixed informational version.
- **OpenAPI**: Generate OpenAPI JSON using ASP.NET Core's native package and map it only in Development. No Swagger UI or production document exposure.
- **Observability**: Use built-in structured `ILogger` logging, W3C Activity trace context and request trace identifiers. Register ASP.NET Core, HttpClient, Runtime, and Npgsql instrumentation. Configure optional OTLP export using `OTEL_EXPORTER_OTLP_*`; Compose does not start a collector.
- **Testcontainers image**: Reuse `postgis/postgis:18-3.6` and the amd64 platform in integration tests. Tests verify connectivity, `PostGIS_Full_Version()`, readiness transitions, system info and Problem Details against the actual API/test database.
- **Architecture tests**: Parse project references to assert exact allowed edges, use NetArchTest.Rules for compiled type dependencies, prohibit EF/ASP.NET/Npgsql references from Domain, and verify endpoint code does not depend on DbContext types.

## Implementation Sequence

This sequence is an outline for the separate task-generation phase; it is not a substitute for the actionable `tasks.md` produced by `/speckit-tasks`.

1. Scaffold solution, shared build/package settings, local EF tool manifest and seven projects; encode only the approved project references.
2. Add the immutable event abstraction, Application DI/validation registration and focused domain tests without adding business features.
3. Configure Infrastructure DbContext, PostgreSQL/PostGIS mapping, explicit empty baseline migration, connection health check and DI.
4. Add Minimal API composition, liveness/readiness/system-info endpoints, Problem Details, validation filter, Development-only OpenAPI and telemetry.
5. Add real PostgreSQL/PostGIS integration tests and architecture tests that assert project metadata and compiled type boundaries.
6. Add multi-stage Docker image, Compose services and persistent volume, `.env.example`, README/migration/environment docs, ADR, and GitHub Actions CI.
7. Verify restore, Release build, `dotnet test --solution Pace.sln --configuration Debug`, local Docker/host startup, all three endpoints, database connectivity, PostGIS and architecture rules using [quickstart.md](quickstart.md).

## Risks and Mitigations

| Risk | Impact | Mitigation / verification |
|---|---|---|
| Official PostGIS image is amd64-only | Apple Silicon may run slower or fail without emulation | Declare `platform: linux/amd64`; verify Docker Desktop emulation locally and document the prerequisite. |
| PostgreSQL 18 changed its data volume path | Wrong mount can lose persistence or initialize unexpectedly | Mount named volume at `/var/lib/postgresql`; verify data survives a Compose restart. |
| Npgsql 10.0.3 requires EF Core 10.0.4+ | Restore/build compatibility failure if versions are independently pinned | Pin EF and tools at 10.0.14; centralize versions and run restore/build in CI. |
| No business aggregate exists yet | A migration workflow can appear configured but remain untested | Use an empty, versioned baseline and apply it against real PostgreSQL in integration validation. |
| EF provider has no entities to map | Risk of inventing business tables solely for migration setup | Keep the DbContext model empty; test connectivity and PostGIS with infrastructure checks, not placeholder entities. |
| No OTLP collector is in scope | Instrumentation may not be exported in local Compose | Make export endpoint configurable and optional; document that an OTLP-compatible receiver is required for exported telemetry. |
| Testcontainers needs Docker and image pulls | Integration tests may fail in restricted CI or local environments | Run in Docker-enabled CI; make Docker prerequisite explicit and report container startup failures clearly. |
| OpenTelemetry data can leak sensitive values | Sensitive request/database attributes may enter telemetry | Avoid custom enrichment, preserve query redaction, keep tags low-cardinality, and test documented privacy policy. |
| Native OpenAPI/health response details can drift | Documentation and behavior may diverge | Keep `contracts/openapi.yaml` reviewed with endpoint metadata and exercise the contract in integration tests. |

## Complexity Tracking

No constitution violations remain. The three test projects and four production projects are explicitly mandated; no additional layer, repository abstraction, mediator, exporter service, broker, or business module is introduced.
