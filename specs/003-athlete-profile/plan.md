# Implementation Plan: SPEC-003 — Athlete Profile Management

**Branch**: None created; setup reports feature-derived `003-athlete-profile`, but this workspace is not a Git repository.
**Date**: 2026-11-28 | **Spec**: [spec.md](spec.md) | **Original input**: [source-request.md](source-request.md)
**Stage**: Phase 0 research and Phase 1 design complete; task generation and production implementation complete; final verification is recorded in quickstart.md.

## Summary

Extend the existing PACE solution with private current-athlete creation, retrieval and atomic partial updates. Preserve SPEC-001 foundation and SPEC-002 JWT/error contracts. Resolve a trusted active local identity through an Identity-owned application contract; own athlete rules in Domain and store the aggregate through a focused Infrastructure repository. Reuse the existing Problem Details responder/service and append only the approved lowercase athlete codes. Enforce one profile per identity, normalized username uniqueness and application-managed revision concurrency at the database boundary.

## Technical Context

**Language/Version**: Existing C# / .NET 10 target and SDK policy.
**Primary Dependencies**: Existing ASP.NET Core Minimal APIs and System.Text.Json, FluentValidation 12.2.0, EF Core 10.0.14, Npgsql 10.0.3 and current PostgreSQL/PostGIS provider. No new production package is required; retain Directory.Packages.props pins. Use framework entity-tag parsers rather than an HTTP/patch library.
**Storage**: Existing PostgreSQL 18/PostGIS 3.6 and PaceDbContext; additive athletes.athletes schema/table only. Keep identity schema and previous migrations unchanged.
**Testing**: Existing xUnit v3, PostgreSQL/PostGIS Testcontainers, WebApplicationFactory, deterministic signed-JWT discovery fixture, Kestrel transport fixture and NetArchTest suites.
**Target Platform**: Existing Linux Docker API; future native Flutter client consumes these interfaces.
**Project Type**: REST API extension within the four existing production projects.
**Performance Goals**: Indexed single-owner/username lookups; no external provider/userinfo request for profile operations. No collection endpoints, invented throughput SLA or new distributed cache. Record query count/duration and inspect indexes during acceptance.
**Constraints**: No Domain/Application HTTP/EF/JWT types; no direct Athletes access to Identity storage; no new auth system, generic repository, middleware, request replay store, broker or production project. Never log measurements or complete profile bodies.
**Scale/Scope**: One private profile per registered identity; no public/profile-by-id/search endpoints or measurement history. Twenty-request race scenarios are correctness acceptance, not a capacity claim.

## Constitution Check

Pre-research gates PASS: existing graph/boundaries and approved input have no constitutional conflict. Post-design gates PASS by design; runtime evidence and ADR review remain implementation/release work.

| Principle | Design evidence / acceptance enforcement |
| --- | --- |
| I, IV: strict boundaries and simplicity | Same four projects/reference edges; focused repository only for the concrete Athlete aggregate; no new packages or framework types in inner layers. Architecture tests enforce it. |
| II, III: domain/CQRS | Athlete protects invariants with immutable value objects and one atomic change operation; CreateAthlete/UpdateAthlete/GetCurrentAthlete slices return transport-free Result/AthleteDto. No event bus or unused events. |
| V: ownership/integrity | Own schema, unique identity/username constraints, restricted owner FK, exact decimal checks, UTC and version concurrency; explicit additive migration deployment. |
| VI, XVI: API/errors | Versioned routes, RFC 9457 / RFC 7807-compatible shared shape, one responder, allowlisted lowercase codes, distinct 422/412/428 mappings; Identity validation remains 400 validation_failed. |
| VIII: privacy/security | Existing Bearer validation reused; resolve active local identity through approved Identity port; owner-scoped operations only, no measurement logging/public disclosure. |
| X, XI: observability/testing | Existing safe traces/logs; real JWT and PostgreSQL race/constraint tests plus existing regression/architecture suites. |
| XII–XIV: design/change records | User spec and clarification retained; [proposed ADR-0004](../../docs/adr/0004-athlete-profile-consistency.md) records persistence/concurrency contracts. No accepted ADR is rewritten. |

Technical decisions below resolve remaining implementation details without changing the accepted product scope. The earlier SPEC-002 ADR review state is not automatically changed by this plan. No constitution amendment is required.

## Project Structure

### Documentation (this feature)

- plan.md; research.md; data-model.md; sequences.md; testing-strategy.md; quickstart.md.
- contracts/openapi.yaml; contracts/behavior.md (errors, revision selectors, field-presence and identity boundary).
- Existing spec.md, source-request.md and checklists/requirements.md remain unchanged.
- tasks.md contains the generated implementation sequence.

### Source Code (planned changes; repository root)

| Location | Planned responsibility |
| --- | --- |
| src/Pace.Domain/Athletes/Athlete.cs | Aggregate id/owner, private mutation, atomic candidate validation, one new version per actual change |
| src/Pace.Domain/Athletes/{Username,DisplayName,PhysicalMeasurements,DistanceUnit}.cs | Only value objects/enums needed for the approved invariants; no ORM or JSON attributes |
| src/Pace.Application/Identity/{ICurrentIdentityResolver,CurrentIdentityResolver}.cs | Identity-owned public contract resolving the existing authenticated actor to active local user id |
| src/Pace.Application/Athletes/CreateAthlete/ | Command, validator and handler |
| src/Pace.Application/Athletes/UpdateAthlete/ | Command, validator and handler with transport-free field/revision states |
| src/Pace.Application/Athletes/GetCurrentAthlete/ | Read-only query and handler |
| src/Pace.Application/Athletes/{IAthleteRepository,AthleteDto,FieldChange,RevisionCondition}.cs | Concrete persistence port and transport-free use-case contracts |
| src/Pace.Infrastructure/Athletes/EfAthleteRepository.cs | Owner-scoped storage, conditional update/no-op check, named-constraint translation |
| src/Pace.Infrastructure/Persistence/Configurations/AthleteConfiguration.cs | Fluent mapping/checks/indexes/FK/concurrency |
| src/Pace.Infrastructure/Persistence/Migrations/ | One new AddAthleteProfiles migration after AddIdentity; no historical migration edits |
| src/Pace.Api/Contracts/Athletes/ | Create/patch/profile transport models and field-presence converter |
| src/Pace.Api/Endpoints/AthleteEndpoints.cs | Three routes, typed mapping, 201/Location and ETag headers; no business rules/DbContext |
| src/Pace.Api/Athletes/{AthleteRevisionCodec,AthleteResultMapper}.cs | HTTP ETag syntax and endpoint success adapter; errors delegate to existing ApplicationResultMapper/ApiProblemResponder |
| src/Pace.Api/ErrorHandling/ErrorCatalog.cs | Additive code descriptors only; retain existing codes/statuses |
| src/Pace.Api/Authentication/, RateLimiting/, Program.cs | Minimal authenticated-self policy, athlete endpoint limits and composition; existing provider configuration unchanged |
| tests/Pace.UnitTests/Athletes/, tests/Pace.IntegrationTests/Athletes/ | Domain/use-case/serializer/real-database/JWT/contract/privacy/concurrency cases |
| tests/Pace.ArchitectureTests/ | Extend existing graph/type-boundary checks |

**Structure Decision**: Vertical slices inside existing projects. Athlete persistence is implemented in Infrastructure; the repository interface lives with the application slice. The existing scoped/context-factory registrations are reused; no second DbContext or identity persistence adapter is created.

## Identity and authorization boundary

The actual SPEC-002 ICurrentActor exposes only validated Issuer/Subject, not the internal Guid. Do not cast a subject to IdentityId or change JWT claims to contain internal ids. Add scoped ICurrentIdentityResolver in Application.Identity with ResolveAsync(CancellationToken) returning Result<Guid>. Its implementation composes the existing ICurrentActor and IIdentityStore.FindAsync; that Identity-owned operation already returns identity_disabled, identity_registration_required or an active IdentityDto. Return its Id on success and propagate known errors unchanged. Never call another handler or query identity tables from athlete handlers/repository.

Each athlete handler resolves this port before business validation/storage. The read never registers anything. Eligibility is a request-time check, repeated on every operation; no cross-module lock or new account lifecycle endpoint is introduced. A subsequent request after deactivation must be denied. In-flight account changes are not promised to invalidate a request that already passed eligibility.

Add `athletes.self` policy requiring the existing trusted authenticated user. Do not require identity.read/identity.register scopes for athlete use cases and do not introduce provider-specific athlete scope provisioning: the approved eligibility rule is authenticated + active local owner. Existing identity policies remain untouched. Owner filtering uses the resolved Guid on all repository paths; body/query fields cannot override it. Even a valid foreign profile ETag cannot select another owner.

## Domain and application behavior

### Aggregate invariants

Username lowercases ASCII A–Z only, without trimming; canonical regex is `^[a-z][a-z0-9_.]{2,23}$`. Reserved set is the seven approved names. DisplayName trims outer Unicode whitespace, preserves inner spacing/Unicode and rejects controls; count 2–60 Unicode scalar values. PhysicalMeasurements uses optional decimals, inclusive ranges 80–250 cm and 20–350 kg, at most two fractional places; no clamping or rounding. Missing create preference defaults to Kilometers; explicit null/unknown preference is invalid. Athlete display name is independent of Identity display name.

CreateProfile establishes immutable server Guid id and resolved owner Guid, CreatedAtUtc == UpdatedAtUtc, and random nonempty Guid Version. Use DateTime with Kind.Utc consistently for this aggregate to follow the supplied model; PostgreSQL timestamptz and UTC JSON remain compatible with existing APIs. Inject TimeProvider into use-case orchestration and pass UTC instants to domain methods for deterministic tests. Do not change the existing Identity timestamp types.

A single aggregate ApplyProfileChanges operation builds and validates the complete candidate before assigning any fields. It may delegate to value objects, but advances UpdatedAtUtc/Version only once per actual aggregate change. No-op returns unchanged state/version/time; no partial mutation survives an exception. Never generate domain events without a real consumer; none is introduced here.

### Use-case ports and results

IAthleteRepository supports only FindByOwnerAsync, IsUsernameTakenAsync(excluding current athlete id on rename), CreateAsync and SaveChangesAsync(candidate, originalVersion, changed). Reads return detached aggregate/snapshot; no IQueryable/DbContext/HTTP types escape. Repository methods return typed known persistence outcomes, not exception-message parsing. AthleteDto contains public profile fields plus a transport-free Version used by Api to make the ETag; the Version and IdentityId are omitted from the JSON response.

- Create: resolve eligible owner → validate → check existing owner profile first → check canonical username → create aggregate → atomic insert → return created DTO.
- Get current: resolve eligible owner → owner lookup → DTO or athlete_not_found; never mutate.
- Update: resolve eligible owner → owner lookup → validate supplied fields/patch shape → evaluate revision condition → check changed username availability → atomically apply domain candidate → conditional save/check → return DTO. Empty update is 422; no resource is 404. Duplicate profile takes precedence over a taken username during sequential preflight. After either known uniqueness violation, dispose the failed context and recheck the owner in a fresh context: an existing owner profile takes precedence, including same-owner/same-username races. Otherwise translate only the named username constraint; unknown constraints remain unexpected faults.

Syntactic JSON/type/member errors occur at binding and retain 400/415; user authentication/endpoint limit enforcement runs before binding as in SPEC-002. For well-bound requests, eligibility precedes validation (inactive identity →403); missing profile precedes update revision checks (404). Field validation precedes revision evaluation; when valid input is supplied, missing revision →428, unsupported/malformed selector →400, nonmatching revision →412. Tests isolate faults except explicit precedence tests.

## Typed partial-update and HTTP revision contracts

Use a small API `OptionalField<T>` with an explicit IsSpecified flag and converter; missing property is default unspecified, present null is specified-null. Converter must handle null explicitly and reject duplicate or unknown JSON property names; use ordinal camelCase names. No JSON Patch/Merge Patch package or global JSON option change. Translate to Application FieldChange<T> values without JSON/HTTP references. Keep preferredDistanceUnit as a nullable string at transport binding so an unknown string reaches semantic 422; wrong JSON types remain 400. Use the same presence handling on create preference so omitted and null differ.

Send/accept `application/json` only for write bodies. Reject duplicate fields (e.g. two weightKg keys), unknown fields including id/identityId/version, root null, nonobject roots and wrong JSON types as invalid_request 400. A missing body is 400; `{}` PATCH is 422; explicit null required fields is 422; measurement null clears; omission preserves. Wrong request content type is 415. No current endpoint is reconfigured globally.

ETag is a strong quoted exact token `"athlete-<lowercase Guid N>"`. It contains only the random revision, no owner or measurements. POST 201, GET 200 and PATCH 200 all include ETag and Cache-Control: no-store; POST Location is `/api/v1/athletes/me`. Profile JSON does not contain version/identityId. No conditional-GET/304 feature is added in this slice.

Parse If-Match through framework entity-tag parsing into a plain Application RevisionCondition. Compare opaque strings ordinally against the canonical current token, never permissive/case-insensitive Guid parsing. Missing header is Missing (428); present empty/malformed header is Invalid (400). To keep the exact-revision contract simple, accept exactly one entity-tag and reject wildcard or multi-tag selectors as unsupported invalid_request 400; these selectors are valid HTTP syntax generally, but deliberately unsupported by this API. A syntactically valid weak tag can never strongly match and yields 412; a well-formed unknown/differently cased strong tag also yields 412. No selector bypasses optimistic concurrency. See contracts/behavior.md for examples.

## Persistence and concurrency

Add athletes.athletes to existing PaceDbContext with no new production references. Details and named constraints are in data-model.md. Add metadata-only restricted FK to identity.users(id) inside Infrastructure; this does not authorize cross-module reads or a Domain reference from Athlete to User.

Create is one SaveChangesAsync atomic insert; friendly availability checks are advisory. Translate SQLSTATE23505 only for ux_athletes_identity_id → athlete_already_exists and ux_athletes_username → username_already_taken. Never retry by changing owner/username or return another user's record.

Configure Guid Version IsConcurrencyToken and ValueGeneratedNever. Load detached by owner; retain original version. On save, attach the candidate in an operation-local context, set OriginalValue for Version, and mark only editable fields, UpdatedAtUtc and Version modified. IdentityId, Id and CreatedAtUtc are never updated. EF's UPDATE compares primary key + original Version; a DbUpdateConcurrencyException here becomes athlete_concurrency_conflict 412. Do not reuse Identity's generic 409 concurrency_conflict mapping for athlete edits.

No-op updates still check the expected revision at the repository boundary: in a short READ COMMITTED transaction, select the owner row with the expected version FOR UPDATE, return its snapshot unchanged and commit without UPDATE. If absent, return concurrency conflict. This prevents declaring success for a revision already superseded before the final check while retaining the no-op version/time rule. Locks are limited to this verification path; state-changing writes remain optimistic. No application lock, distributed lock, automatic reload/overwrite or blind retry is introduced.

Known transient Npgsql failures, including the established EF wrapper, become service_unavailable; other database errors remain internal_error. Do not auto-run migrations, EnableRetryOnFailure or any hidden client replay. Cancellation propagates; a lost post-commit response must be reconciled by a fresh GET, not assumed rolled back.

## Centralized error integration

Extend ErrorCatalog additively with the accepted table; keep ApiProblemResponder/IProblemDetailsService/IProblemDetailsWriter and authentication challenge/forbid ownership intact. No Athlete-specific exception middleware or serializer. New `ErrorKind.PreconditionRequired` / `PreconditionFailed` are transport-independent application categories; API alone maps them to 428/412. Map Validation+validation_error to 422 while Validation+validation_failed stays 400; allow Validation+invalid_request for a rejected revision selector with no private field values. Append NotFound/Conflict descriptors for athlete codes. Preserve unknown-result fail-closed500 behavior and all existing shared descriptors.

AthleteResultMapper sets only successful 201/200, Location/ETag/cache headers and serializes the explicit API response. On failure, delegate to existing ApplicationResultMapper and shared responder; do not set content headers/body before error handling. Existing ForbidAsync and Bearer WWW-Authenticate semantics remain. Shared fields include urn:pace:problem:<code>, traceId, errorCode, optional errors and validationErrors. Retain query-free instance and no private attempted values in validation messages.

Add athlete-specific 60/minute create and update and 120/minute read fixed-window policies using the existing registration mechanism, zero queue and configurable positive limits. Use current issuer+subject partitions as SPEC-002; health/system policies stay unchanged. OnRejected uses the existing responder and lease-derived Retry-After. Limits are per instance, not a distributed abuse guarantee.

## Delivery and verification checkpoints

| Checkpoint | Work to execute later | Required evidence |
| --- | --- | --- |
| Foundation | Identity resolver, application contract additions, catalog mappings and API field/revision adapters | Independent resolver/contract tests, unchanged Identity status/code behavior |
| US1 + US4/US5 baseline | Domain/create slice, mapping/migration, private authorization and shared errors | One owner/profile, twenty-create username/owner races, no private disclosure |
| US2 | Owner read, DTO/response mapping, ETag/location | Existing/absent profile, no writes, fresh-request persistence, protected cache headers |
| US3 | Partial updates, explicit clears, conditional version saves and no-op path | Omitted/null matrix, stale/missing selectors, concurrent updates/renames, atomic rollback |
| Full feature | OpenAPI, all error/header cases, architectural and prior regressions | testing-strategy.md complete, Release build and all test projects, migration SQL review |

US4 privacy and US5 shared errors are part of every delivered operation, not deferred security work. A minimal demonstrable increment is create + current read with ownership/error protection. The generated tasks.md follows these checkpoints; implementation evidence is recorded in quickstart.md.

## Deployment and compatibility

Generate the next migration in Infrastructure with Infrastructure as startup project through the current design-time factory. Review idempotent SQL; apply explicitly before athlete routes are enabled. Preserve InitialBaseline/AddIdentity/PostGIS. Binary rollback leaves the additive schema/data intact; no automatic DROP or data deletion. No new external service/provider client/credential is needed. Existing Identity endpoints, scopes, health and OIDC configuration remain unchanged.

Physical data retention/deletion and production TLS/encryption/backups remain the constitution's existing release prerequisites; no public deletion/admin/history endpoint is inferred. Reserve schema changes and new product capabilities for later specs. Keep measurement payloads and usernames out of diagnostic tags/log bodies; log allowlisted codes/trace metadata only.

## Complexity Tracking

No constitutional violation is introduced. Typed field presence is necessary to distinguish omission from clearing. One Identity resolver is justified by the actual missing internal-id contract; the concrete aggregate repository is justified by uniqueness/concurrency persistence semantics. The no-op conditional row check is limited to preserving revision correctness without manufacturing a version change. No speculative base AggregateRoot class or domain events are needed.

## Outputs and post-design review

See [research.md](research.md), [data-model.md](data-model.md), [contracts/openapi.yaml](contracts/openapi.yaml), [contracts/behavior.md](contracts/behavior.md), [sequences.md](sequences.md), [testing-strategy.md](testing-strategy.md) and [quickstart.md](quickstart.md). All design unknowns are resolved, including code compatibility, owner resolution, exact decimal rejection, field presence and version semantics. Constitution checks pass at design level; proposed ADR review and runtime acceptance are pending future execution, not grounds for claiming implementation complete.
