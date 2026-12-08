# Tasks: PACE Backend Foundation

**Input**: Design documents from `specs/001-pace-backend-foundation/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/openapi.yaml](contracts/openapi.yaml), [quickstart.md](quickstart.md)

**Tests**: Required by SPEC-001 and the planning request. Add meaningful behavior assertions; do not add placeholder tests.

**Organization**: Tasks are grouped by user story so each story can be verified as an incremental delivery after the shared foundation.

## Phase 1: Setup

**Purpose**: Create the solution and shared project configuration.

- [X] T001 Create `Pace.sln`; scaffold `Pace.Domain`, `Pace.Application`, and `Pace.Infrastructure` as class libraries, `Pace.Api` as an ASP.NET Core Minimal API project, and the three test projects as xUnit projects at `src/Pace.Domain/Pace.Domain.csproj`, `src/Pace.Application/Pace.Application.csproj`, `src/Pace.Infrastructure/Pace.Infrastructure.csproj`, `src/Pace.Api/Pace.Api.csproj`, `tests/Pace.UnitTests/Pace.UnitTests.csproj`, `tests/Pace.IntegrationTests/Pace.IntegrationTests.csproj`, and `tests/Pace.ArchitectureTests/Pace.ArchitectureTests.csproj`.
- [X] T002 [P] Configure `Directory.Build.props` for `net10.0`, nullable reference types, implicit usings, deterministic builds, warnings as errors, and assembly/package version `1.0.0`.
- [X] T003 [P] Pin the stable package matrix from `research.md` in `Directory.Packages.props`, including EF/Npgsql, NetTopologySuite, FluentValidation, OpenTelemetry, xUnit v3, Testcontainers, and NetArchTest.Rules versions.
- [X] T004 [P] Add the approved project references and explicit `PackageReference` entries to the seven `.csproj` files: Application -> Domain plus FluentValidation DI; Infrastructure -> Application and Domain plus EF Design and Npgsql EF/PostGIS; API -> Application and Infrastructure plus ASP.NET Core OpenAPI, Npgsql OpenTelemetry, and other OpenTelemetry packages; UnitTests -> Domain plus xUnit/Test SDK/VSTest adapter; IntegrationTests -> API plus xUnit, ASP.NET Core Testing, Testcontainers PostgreSQL, and Npgsql; ArchitectureTests -> all four production projects plus xUnit and NetArchTest.Rules. Domain has no PACE or framework package references.
- [X] T005 [P] Add a local `dotnet-ef` 10.0.14 tool manifest in `.config/dotnet-tools.json`.
- [X] T006 [P] Create `.env.example` with placeholder-only local settings and a database-only `docker-compose.yml` service using `postgis/postgis:18-3.6`, `linux/amd64`, a named volume at `/var/lib/postgresql`, loopback-only port binding, and a `pg_isready` health check.

---

## Phase 2: Foundational

**Purpose**: Provide shared application, persistence, API-host, and real-database test infrastructure required before story work.

- [X] T007 [P] Define the consumed readiness boundary `IDatabaseReadinessProbe` in `src/Pace.Application/Health/IDatabaseReadinessProbe.cs` and register Application services and FluentValidation discovery in `src/Pace.Application/DependencyInjection.cs`.
- [X] T008 [P] Add an empty `PaceDbContext` with no business DbSets in `src/Pace.Infrastructure/Persistence/PaceDbContext.cs`.
- [X] T009 Register `PaceDbContext` with configuration-driven Npgsql/NetTopologySuite and implement its `IDatabaseReadinessProbe` using asynchronous `CanConnectAsync` in `src/Pace.Infrastructure/DependencyInjection.cs` and `src/Pace.Infrastructure/Persistence/EfDatabaseReadinessProbe.cs`.
- [X] T010 [P] Add a reusable xUnit collection fixture that starts `postgis/postgis:18-3.6` and verifies container readiness in `tests/Pace.IntegrationTests/Infrastructure/PostgresFixture.cs`.
- [X] T011 Compose the host in `src/Pace.Api/Program.cs` by registering Application and Infrastructure, loading external configuration, and exposing a testable `Program` entry point for `WebApplicationFactory`.
- [X] T012 Add `PaceApiFactory` in `tests/Pace.IntegrationTests/Infrastructure/PaceApiFactory.cs` to start the actual Minimal API host with the fixture connection string and Development environment.

**Checkpoint**: Solution projects compile, integration tests can start a real PostGIS database, and the API host is available to each user-story test.

---

## Phase 3: User Story 1 - Run and Inspect the Backend (Priority: P1) 🎯 MVP

**Goal**: Start the API and verify liveness, readiness, system information, and Development OpenAPI.

**Independent Test**: Run the P1 integration tests against the test PostGIS container, then follow `specs/001-pace-backend-foundation/quickstart.md` to start PostgreSQL and run the API from the host.

### Tests for User Story 1

- [X] T013 [US1] Add integration tests in `tests/Pace.IntegrationTests/Api/SystemEndpointsTests.cs` asserting liveness is HTTP 200 without a usable database, readiness is HTTP 200 with PostgreSQL and HTTP 503 without or with malformed connection settings, system info matches the exact `PACE`/`1.0.0`/`Running` contract, OpenAPI is available in Development, and OpenAPI is not exposed in Production.

### Implementation for User Story 1

- [X] T014 [P] [US1] Map `/health/live` and `/health/ready` in `src/Pace.Api/Endpoints/HealthEndpoints.cs`; return JSON `Healthy`/`Unhealthy`, HTTP 200/503 respectively, and keep liveness independent of PostgreSQL.
- [X] T015 [P] [US1] Map `GET /api/v1/system/info` in `src/Pace.Api/Endpoints/SystemEndpoints.cs` with exactly `application`, `version`, and `status` and no sensitive configuration.
- [X] T016 [US1] Register and map the native `v1` OpenAPI document only in Development from `src/Pace.Api/Program.cs`; ensure the generated document includes the three required endpoints.
- [X] T017 [US1] Update `specs/001-pace-backend-foundation/quickstart.md` with host-based API startup commands, required environment settings, endpoint requests, and expected status/body results for the P1 workflow.

**Checkpoint**: The API runs from the host; liveness, readiness, system info, and Development-only OpenAPI pass independently against real PostgreSQL.

---

## Phase 4: User Story 2 - Prepare and Verify Persistence (Priority: P2)

**Goal**: Run PostgreSQL/PostGIS locally, verify database-specific capabilities, and manage schema changes explicitly.

**Independent Test**: Run `tests/Pace.IntegrationTests/Persistence/PostgisAndMigrationTests.cs` against a real PostGIS container, apply the baseline migration, and verify PostGIS and migration history without creating business tables.

### Tests for User Story 2

- [X] T018 [US2] Add integration tests in `tests/Pace.IntegrationTests/Persistence/PostgisAndMigrationTests.cs` that connect to PostgreSQL, assert `PostGIS_Full_Version()` returns a version, apply the baseline migration, assert it is recorded, and verify no business tables are created.

### Implementation for User Story 2

- [X] T019 [US2] Add `PaceDbContextFactory` in `src/Pace.Infrastructure/Persistence/PaceDbContextFactory.cs` so EF tooling builds the context from external configuration without connecting to production or embedding credentials.
- [X] T020 [US2] Generate the versioned `InitialBaseline` migration and model snapshot under `src/Pace.Infrastructure/Persistence/Migrations/`; enable PostGIS but keep `Up` and `Down` free of business table changes.
- [X] T021 [P] [US2] Create the multi-stage API image in `Dockerfile`, restoring and publishing `Pace.Api` from `Pace.sln` and running it on the .NET 10 runtime image as a non-root user.
- [X] T022 [US2] Extend `docker-compose.yml` with the API build, port 8080, database health dependency, runtime environment configuration, and an API liveness health check while retaining the persistent PostgreSQL volume.
- [X] T023 [P] [US2] Document migration creation, inspection, explicit application, idempotent script generation, and the no-auto-migrate production rule in `docs/database-migrations.md`.
- [X] T024 [P] [US2] Document every variable used by `docker-compose.yml` and the API connection configuration in `docs/environment-variables.md`, identifying placeholders and prohibiting committed real secrets.
- [X] T025 [US2] Update `specs/001-pace-backend-foundation/quickstart.md` with Compose full-stack startup, `PostGIS_Full_Version()` verification, migration commands, persistent-volume restart checks, and non-destructive shutdown instructions.

**Checkpoint**: PostgreSQL/PostGIS is persistent and healthy in Compose; EF tooling and real-database integration tests apply the empty baseline without auto-migrating production.

---

## Phase 5: User Story 3 - Enforce Boundaries and Diagnose Failures (Priority: P3)

**Goal**: Test architectural boundaries, return safe Problem Details, correlate requests, and run quality gates in CI.

**Independent Test**: Run the Domain, architecture, and error-response tests; inspect correlation and redaction behavior; then run the GitHub Actions workflow against the solution.

### Tests for User Story 3

- [X] T026 [P] [US3] Add `tests/Pace.UnitTests/Domain/DomainEventTests.cs` asserting event identity, UTC occurrence time, immutable properties, and value equality for a test-derived event without starting PostgreSQL.
- [X] T027 [P] [US3] Add `tests/Pace.ArchitectureTests/ProjectReferenceRulesTests.cs` that parses the seven `.csproj` files and asserts every required edge, rejects every forbidden edge, and detects cycles in the production graph.
- [X] T028 [P] [US3] Add `tests/Pace.ArchitectureTests/LayerDependencyRulesTests.cs` using NetArchTest.Rules to reject framework/persistence dependencies from Domain, forbidden layer dependencies, and endpoint dependencies on `PaceDbContext`.
- [X] T029 [P] [US3] Add `tests/Pace.IntegrationTests/Api/ProblemDetailsTests.cs` asserting an unknown route returns HTTP 404 with `application/problem+json` and a trace identifier, and directly invoke the exception handler with a synthetic exception on `DefaultHttpContext` to assert no stack trace or sensitive detail is returned; do not add a public test-only API route.

### Implementation for User Story 3

- [X] T030 [US3] Implement the immutable abstract `DomainEvent` record in `src/Pace.Domain/Events/DomainEvent.cs` with constructor-supplied `EventId` and UTC `OccurredAtUtc` fields and no infrastructure dependencies.
- [X] T031 [US3] Implement `GlobalExceptionHandler` and `ProblemDetailsConfiguration` in `src/Pace.Api/ErrorHandling/GlobalExceptionHandler.cs` and `src/Pace.Api/ErrorHandling/ProblemDetailsConfiguration.cs`; emit RFC 9457 responses with matching HTTP status and `traceId`, and suppress internal detail in Production.
- [X] T032 [US3] Configure structured framework logging, ASP.NET Core/HttpClient/runtime instrumentation, Npgsql tracing, and optional OTLP export through standard environment variables in `src/Pace.Api/Observability/TelemetryExtensions.cs`; do not attach secrets, request bodies, or precise location data.
- [X] T033 [US3] Wire exception handling, status-code Problem Details, request correlation, and `AddPaceObservability` into the composition pipeline in `src/Pace.Api/Program.cs` without adding a public test-only error endpoint.
- [X] T034 [US3] Create `.github/workflows/ci.yml` to install .NET 10, restore `Pace.sln`, build Release, and run all unit, integration, and architecture tests in Debug with Docker available.
- [X] T035 [P] [US3] Document the four-layer dependency graph, project responsibilities, module boundaries, composition root, and ADR decision in `docs/architecture.md`.
- [X] T036 [P] [US3] Add ADR workflow and decision-record structure to `docs/adr/README.md`, linking the accepted `docs/adr/0001-pace-project-naming.md` record.
- [X] T037 [US3] Create `README.md` with prerequisites, host and Compose run modes, health/API links, test commands, links to `docs/architecture.md`, `docs/database-migrations.md`, `docs/environment-variables.md`, and `specs/001-pace-backend-foundation/quickstart.md`.

**Checkpoint**: Domain tests run without PostgreSQL; architecture violations fail automated tests; HTTP errors are safe and correlated; CI runs the complete test suite.

---

## Phase 6: Polish & Cross-Cutting Validation

**Purpose**: Prove the complete foundation works through the documented local and CI workflows.

- [X] T038 Restore and build the complete `Pace.sln` in Release, fix warnings treated as errors, and confirm all seven projects compile.
- [X] T039 Run `dotnet test --solution Pace.sln --configuration Debug` with Docker available and confirm `Pace.UnitTests`, `Pace.IntegrationTests`, and `Pace.ArchitectureTests` all pass.
- [X] T040 Start the complete stack with `docker-compose.yml`, verify all three API endpoints and PostgreSQL/PostGIS health, restart the database service, and verify the named volume preserves data as documented in `specs/001-pace-backend-foundation/quickstart.md`.
- [X] T041 Execute the host-based setup and endpoint checks in `specs/001-pace-backend-foundation/quickstart.md`, including Production OpenAPI suppression and safe Problem Details behavior; correct the guide if any command or expected result diverges.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: Starts from the approved plan; project scaffolding precedes project references and shared settings.
- **Foundational (Phase 2)**: Depends on Setup and blocks all user stories. It provides application/Infrastructure registration, the database probe, and test-host fixtures.
- **User Story 1 (Phase 3)**: Depends on Setup and Foundation. It is the MVP and can be verified using the database-only Compose service plus the API run from the host.
- **User Story 2 (Phase 4)**: Persistence tests can start after Foundation; the full Compose stack task also depends on the API endpoints from US1. The phase follows US1 to keep the runnable workflow coherent.
- **User Story 3 (Phase 5)**: Depends on Foundation and the API host from US1. Its architecture/domain tests can run in parallel with US2; its final Program wiring follows US1 endpoint registration.
- **Polish (Phase 6)**: Depends on all three stories.

### User Story Dependencies

- **US1 (P1)**: Requires Setup and Foundation; no dependency on persistence migrations or later stories.
- **US2 (P2)**: Database and migration tests require Foundation. Full-stack Compose validation additionally requires the US1 API endpoints.
- **US3 (P3)**: Domain and architecture tests require project scaffolding; API error and telemetry work requires the US1 host. It can otherwise progress independently of US2.

### Dependency Graph

```text
Setup (T001-T006)
        |
Foundation (T007-T012)
        |
        +--> US1 P1 MVP (T013-T017)
                 |              \
                 +--> US2 P2    +--> US3 P3
                       \             /
                        +--> Polish (T038-T041)
```

### Parallel Opportunities

- **Setup**: After T001, T002, T003, T004, T005, and T006 touch separate files and can proceed in parallel; T004 requires the project paths established by T001.
- **Foundation**: T007, T008, and T010 are independent; T009 follows T007/T008; T011 follows T007/T009; T012 follows T010/T011.
- **US1**: T014 and T015 are independent endpoint files after T013; T016 wires them after both exist. T017 can proceed alongside endpoint implementation.
- **US2**: T019 can proceed with T021 and the documentation tasks after T018; T020 follows T019; T022 follows T021; T025 follows T022.
- **US3**: T026-T029 are independent test files. T030 follows T026; T031 follows T029; T032 is independent of T031; T033 follows T031/T032 and US1 Program wiring.
- **Different stories**: After US1, US2 persistence/migration work and US3 Domain/architecture/error handling can proceed in parallel if Program and shared documentation edits are coordinated.

### Parallel Example: User Story 1

```text
After T013 is written:
Task: T014 implement health endpoints in src/Pace.Api/Endpoints/HealthEndpoints.cs
Task: T015 implement system info in src/Pace.Api/Endpoints/SystemEndpoints.cs

After both endpoint files are complete:
Task: T016 wire OpenAPI and endpoint mappings in src/Pace.Api/Program.cs
```

### Parallel Example: User Story 2

```text
After T018 persistence tests are written:
Task: T019 add the design-time factory in src/Pace.Infrastructure/Persistence/PaceDbContextFactory.cs
Task: T021 add the multi-stage image in Dockerfile
Task: T023 document migrations in docs/database-migrations.md
Task: T024 document variables in docs/environment-variables.md

After T019:
Task: T020 generate the baseline migration in src/Pace.Infrastructure/Persistence/Migrations/
After T021:
Task: T022 add the API service to docker-compose.yml
```

### Parallel Example: User Story 3

```text
Task: T026 add DomainEvent tests in tests/Pace.UnitTests/Domain/DomainEventTests.cs
Task: T027 add project-reference tests in tests/Pace.ArchitectureTests/ProjectReferenceRulesTests.cs
Task: T028 add layer rules in tests/Pace.ArchitectureTests/LayerDependencyRulesTests.cs
Task: T029 add Problem Details tests in tests/Pace.IntegrationTests/Api/ProblemDetailsTests.cs

After their corresponding tests:
Task: T030 implement src/Pace.Domain/Events/DomainEvent.cs
Task: T031 implement src/Pace.Api/ErrorHandling/GlobalExceptionHandler.cs
Task: T032 configure src/Pace.Api/Observability/TelemetryExtensions.cs
```

## Implementation Strategy

### MVP First: User Story 1

1. Complete Setup and Foundation.
2. Write T013, then implement health/system endpoints and Development OpenAPI.
3. Run the P1 integration tests using real PostgreSQL/PostGIS.
4. Follow the host-based P1 path in `specs/001-pace-backend-foundation/quickstart.md` and confirm liveness, readiness, system info, and OpenAPI.
5. Stop at the US1 checkpoint; the API is independently demonstrable without waiting for migrations or business features.

### Incremental Delivery

1. Deliver US1 as the runnable API MVP.
2. Add US2 migrations, PostGIS verification, full Docker Compose stack, and persistence documentation.
3. Add US3 architectural enforcement, safe Problem Details, OpenTelemetry, ADR guidance, and CI.
4. Complete Polish validation against `Pace.sln`, `docker-compose.yml`, and `specs/001-pace-backend-foundation/quickstart.md`.

## Notes

- Every task uses `- [ ] T###`, optional `[P]`, a required `[USn]` label only in user-story phases, and concrete repository paths.
- Tests are included because SPEC-001 and the planning request explicitly require unit, integration, and architecture suites.
- No task creates business entities, business endpoints, CRUD flows, GPS models, or generic repositories.
- Do not commit generated secrets or run production migrations during API startup.
