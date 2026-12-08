# Research: PACE Backend Foundation

**Date**: 2026-11-04  
**Scope**: Resolve implementation choices and compatibility questions for SPEC-001 before design.

## Decisions

### .NET and EF Core compatibility

- **Decision**: Target .NET 10 and align Microsoft EF packages/tools at `10.0.14`; use Npgsql EF provider and PostGIS plugin at `10.0.3`.
- **Rationale**: The stable Npgsql `10.0.3` provider requires EF Core/Relational `10.0.4` or later within major version 10. EF Core `10.0.14` satisfies that constraint. The spatial plugin is released in lockstep with the provider. Keep `Microsoft.EntityFrameworkCore.Design` and local `dotnet-ef` tool at `10.0.14`.
- **Alternatives considered**: Use EF 10.0.3 to match Npgsql version; rejected because it is below the provider's stated minimum dependency. Use EF 11 prerelease; rejected because stable, mutually compatible releases are required.
- **Packages**: `Microsoft.EntityFrameworkCore.Design` 10.0.14; `dotnet-ef` 10.0.14; `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.3; `Npgsql.EntityFrameworkCore.PostgreSQL.NetTopologySuite` 10.0.3.
- **Sources**: [Npgsql EF provider](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.3), [Npgsql spatial plugin](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL.NetTopologySuite/10.0.3), [EF Design](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Design/10.0.14), [EF tooling](https://www.nuget.org/packages/dotnet-ef/10.0.14), [EF installation guidance](https://learn.microsoft.com/en-us/ef/core/get-started/overview/install).

### PostgreSQL and PostGIS container

- **Decision**: Use the official `postgis/postgis:18-3.6` stable Debian image for local Compose and integration tests. Mount persistent data at `/var/lib/postgresql`, the PostgreSQL 18 volume path. Set `platform: linux/amd64` to run consistently on Apple Silicon Docker Desktop via emulation.
- **Rationale**: The image project recommends this stable image for new users and documents that its supported architecture is amd64. PostgreSQL 18 changes the image volume path from `/var/lib/postgresql/data` to `/var/lib/postgresql`.
- **Alternatives considered**: Use an unpinned `latest` tag; rejected because it makes local runs and CI non-reproducible. Use a PostGIS 3.7 prerelease/development image; rejected because stability is required. Use an unverified third-party ARM image; rejected in favor of the official image and documented emulation.
- **Risk**: Apple Silicon runs the amd64 database image under emulation; Docker Desktop must support amd64 emulation. CI uses amd64 Linux runners. Validate the Compose and Testcontainers flows on the target macOS setup.
- **Sources**: [Official PostGIS Docker image and version guidance](https://github.com/postgis/docker-postgis), [PostgreSQL 18 image volume change](https://github.com/docker-library/postgres/pull/1259).

### Spatial mapping

- **Decision**: Enable Npgsql NetTopologySuite support in Infrastructure's EF provider configuration, but add no GPS or other spatial business model in this increment. Integration tests query `PostGIS_Full_Version()` against the real test database.
- **Rationale**: This establishes and verifies database capability without inventing domain entities.
- **Source**: [Npgsql NetTopologySuite plugin](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL.NetTopologySuite/10.0.3).

### Application validation and OpenAPI

- **Decision**: Use `FluentValidation.DependencyInjectionExtensions` 12.2.0 and `Microsoft.AspNetCore.OpenApi` 10.0.14. Keep OpenAPI JSON enabled only in Development. Add validation registration and a Minimal API endpoint validation filter, but no speculative request DTOs or validators.
- **Rationale**: FluentValidation 12 targets .NET 8 or later; the ASP.NET OpenAPI package targets .NET 10 and natively supports Minimal APIs. Native OpenAPI generation avoids adding Swagger UI or another package not required by the spec.
- **Alternatives considered**: Add MediatR, AutoMapper, or Swashbuckle; rejected because no use case requires them.
- **Sources**: [FluentValidation DI package](https://www.nuget.org/packages/FluentValidation.DependencyInjectionExtensions/12.2.0), [ASP.NET Core OpenAPI](https://www.nuget.org/packages/Microsoft.AspNetCore.OpenApi/10.0.14).

### Error and integration testing

- **Decision**: Use ASP.NET Core `ProblemDetails` and exception-handler/status-code-page middleware. Verify an unmatched route returns RFC 9457 `application/problem+json`, avoiding a public test-only endpoint. Use `Microsoft.AspNetCore.Mvc.Testing` 10.0.14 with `WebApplicationFactory` for the real API host.
- **Rationale**: Minimal API integration tests are supported by `WebApplicationFactory`; status-code-page handling allows a meaningful 404 Problem Details test without exposing a synthetic route.
- **Sources**: [ASP.NET Core integration testing](https://www.nuget.org/packages/Microsoft.AspNetCore.Mvc.Testing/10.0.14), [ASP.NET Core OpenAPI](https://www.nuget.org/packages/Microsoft.AspNetCore.OpenApi/10.0.14).

### OpenTelemetry

- **Decision**: Use OpenTelemetry packages at stable version `1.20.1` for hosting, ASP.NET Core, HttpClient, runtime instrumentation, and OTLP export. Add `Npgsql.OpenTelemetry` 10.0.3 and register its tracing source from the API composition root. Configure exporter from standard `OTEL_EXPORTER_OTLP_*` environment variables; do not add a collector service to Compose.
- **Rationale**: Npgsql's official package provides PostgreSQL command spans. OTLP is vendor-neutral. Export endpoint is optional in local development because no collector is in scope.
- **Privacy**: Do not enrich spans with connection strings, user identifiers, request bodies, secrets, or full GPS values; retain URL query redaction and low-cardinality metric tags.
- **Sources**: [OpenTelemetry hosting](https://www.nuget.org/packages/OpenTelemetry.Extensions.Hosting/1.20.1), [ASP.NET instrumentation](https://www.nuget.org/packages/OpenTelemetry.Instrumentation.AspNetCore/1.20.1), [HTTP instrumentation](https://www.nuget.org/packages/OpenTelemetry.Instrumentation.Http/1.20.1), [runtime instrumentation](https://www.nuget.org/packages/OpenTelemetry.Instrumentation.Runtime/1.20.1), [OTLP exporter](https://www.nuget.org/packages/OpenTelemetry.Exporter.OpenTelemetryProtocol/1.20.1), [Npgsql OpenTelemetry](https://www.nuget.org/packages/Npgsql.OpenTelemetry/10.0.3).

### Test platform and architecture rules

- **Decision**: Use xUnit v3 (`xunit.v3` 4.0.2), the Visual Studio adapter 4.0.1, and `Microsoft.NET.Test.Sdk` 18.11.0 with Microsoft Testing Platform selected in `global.json`. Use `Testcontainers.PostgreSql` 4.16.0 and `NetArchTest.Rules` 1.3.2 for compiled type dependency rules.
- **Rationale**: These stable packages restore on .NET 10. NetArchTest.Rules provides a fluent API for namespace and dependency assertions and is test-framework agnostic. Project-reference rules are also checked directly from project files so compile-time boundaries are enforced independently of type dependency rules.
- **Alternatives considered**: TngTech.ArchUnitNET 0.13.5 has a maintained codebase and an xUnit v3 extension, but the selected implementation uses NetArchTest's smaller framework-neutral API. Pure reflection tests were rejected because the project explicitly requests an architecture testing library or equivalent.
- **Sources**: [xUnit v3](https://www.nuget.org/packages/xunit.v3/4.0.2), [xUnit VSTest adapter](https://www.nuget.org/packages/xunit.runner.visualstudio/4.0.1), [Test SDK](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.11.0), [Testcontainers PostgreSQL](https://www.nuget.org/packages/Testcontainers.PostgreSql/4.16.0), [NetArchTest.Rules](https://www.nuget.org/packages/NetArchTest.Rules/1.3.2), [NetArchTest usage and examples](https://github.com/BenMorris/NetArchTest).

### Database and migrations without business aggregates

- **Decision**: Add only a persistence DbContext and configuration; do not add domain tables or repositories. Create a versioned baseline migration that enables PostGIS so the migration lifecycle can be applied and verified without introducing a speculative business schema. No migration runs automatically at API startup. Use Infrastructure as the EF design-time startup project.
- **Rationale**: The spec requires a working migration mechanism, but explicitly excludes business features and empty repositories. The empty baseline records the schema starting point; future features add migrations when real aggregates require storage.
- **Transaction handling**: Use EF Core DbContext transaction and save behavior; do not add Unit of Work.

### Unspecified performance and scale targets

- **Decision**: Treat throughput, latency, and concurrent-user targets as out of scope for this foundation. Verify startup, endpoint outcomes, and dependency health; do not claim a capacity SLO.
- **Rationale**: The spec defines no workload or performance target and prohibits premature distributed components. The feature's measurable setup and correctness criteria remain the acceptance gates.

## Stable Package Matrix

| Package | Version | Role |
|---|---:|---|
| `Microsoft.EntityFrameworkCore.Design` | 10.0.14 | EF design-time and migrations |
| `dotnet-ef` | 10.0.14 | Local EF CLI tool |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.3 | EF Core PostgreSQL provider |
| `Npgsql.EntityFrameworkCore.PostgreSQL.NetTopologySuite` | 10.0.3 | PostGIS/NetTopologySuite EF mapping |
| `Npgsql.OpenTelemetry` | 10.0.3 | PostgreSQL command tracing |
| `FluentValidation.DependencyInjectionExtensions` | 12.2.0 | Validator discovery/DI |
| `Microsoft.AspNetCore.OpenApi` | 10.0.14 | Minimal API OpenAPI generation |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.14 | API integration host |
| `OpenTelemetry.Extensions.Hosting` | 1.20.1 | Hosted OTel SDK |
| `OpenTelemetry.Instrumentation.AspNetCore` | 1.20.1 | HTTP server spans/metrics |
| `OpenTelemetry.Instrumentation.Http` | 1.20.1 | HttpClient instrumentation |
| `OpenTelemetry.Instrumentation.Runtime` | 1.20.1 | Runtime metrics |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 1.20.1 | Optional OTLP export |
| `xunit.v3` | 4.0.2 | Unit/integration/architecture test framework |
| `xunit.runner.visualstudio` | 4.0.1 | VSTest adapter |
| `Microsoft.NET.Test.Sdk` | 18.11.0 | Test discovery/execution |
| `Testcontainers.PostgreSql` | 4.16.0 | Disposable PostgreSQL test database |
| `NetArchTest.Rules` | 1.3.2 | Compiled-assembly architecture rules |

Re-check stable package versions and runner compatibility when implementation starts; pin package versions centrally and commit the resolved lock state if repository policy enables NuGet lock files.

## Resolved Unknowns

- No production OpenAPI UI is required; the JSON document is available in Development only.
- The API starts without a database migration side effect; readiness reports database reachability separately from liveness.
- PostgreSQL/PostGIS image and data mount path are selected and documented above.
- No production business aggregate or persisted entity is introduced by this foundation.
- No unresolved technical clarification remains for planning.
