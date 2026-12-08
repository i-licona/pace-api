# Implementation Plan: SPEC-004 — Running Activities Management

> **Revision notice — 2026-12-03:** This artifact records the previous Processing-blocking policy. It has not been regenerated or validated against the revised [specification](spec.md). See [revision impact](revision-2026-12-03.md). Previous completed tasks/test results are historical evidence.

**Branch**: None created: this workspace is not a Git repository. Setup resolves feature-derived `004-running-activities` only.
**Date**: 2026-11-30 | **Spec**: [spec.md](spec.md) | **Original input**: [source-request.md](source-request.md)
**Stage**: Phase0 research and Phase1 design complete; Phase2 task breakdown is now available in [tasks.md](tasks.md). Production implementation and migration generation have not started.

## Summary

Extend the existing PACE backend with seven private activity operations and an offline-compatible lifecycle. Resolve trusted IdentityId/AthleteId through an Athletes-owned application contract. Domain protects state/timing and a small current pause state. A transaction commits the version-conditional aggregate change, pause effects and an immutable accepted-operation outcome together. Durable identity-scoped operation identity recognizes exact retries before revalidating new transitions. PostgreSQL enforces one InProgress/Paused/Processing activity per athlete through a partial unique index, including across service instances. Processing remains blocking until future processing exists, exactly as the user confirmed.

Keep existing JWT, Identity/profile behavior, four production projects, package pins, context factory and centralized Problem Details ownership. Use protected keyset cursors for bounded private history. No GPS ingestion, processing worker, fake job, distributed bus/cache or unrelated product capability is introduced.

## Technical Context

**Language/Version**: Existing C#/.NET10 target and global SDK policy.
**Primary Dependencies**: Existing ASP.NET Core Minimal APIs/JWT/OpenAPI10.0.14, FluentValidation12.2.0, EF Core10.0.14, Npgsql/provider10.0.3, OpenTelemetry1.20.1; framework System.Text.Json and Data Protection in Api. No new production NuGet package or project.
**Storage**: Existing PostgreSQL18/PostGIS3.6 and PaceDbContext/IDbContextFactory. Activities-owned running_activities, pause_intervals and lifecycle_operations tables; additive migration after AddAthleteProfiles. Durable external filesystem key ring for cursors, shared by replicas.
**Testing**: Existing xUnit v3, real PostgreSQL/PostGIS Testcontainers, signed-JWT discovery/WebApplicationFactory, deterministic race barriers and architecture tests. Existing201-test SPEC-003 result is historical context, not a fresh SPEC-004 baseline.
**Target Platform**: Existing Linux container deployment, native Flutter client contract; no Flutter source implementation here.
**Project Type**: Versioned REST extension with seven operations under /api/v1/activities.
**Performance Goals**: Indexed owner lookup/history keyset, maximum100 results/101 fetched, bounded root+open-pause mutation reads, no full journal reconstruction or N+1 history queries. Twenty-request races prove correctness, not capacity/SLA. Capture query plans on representative data during implementation.
**Constraints**: No HTTP/JSON/EF/JWT dependency in Domain/Application; no foreign-module persistence access; no mutation replay/retry execution strategy; no strong ETag for changing live durations; no implicit migrations or physical deletion. Immutable accepted replay metadata persists for the activity lifetime.
**Scale/Scope**: One non-terminal run per resolved user/athlete, unlimited retained terminal history subject to ordinary storage operation, opaque paginated reads. No invented throughput/uptime benchmark or maximum offline-age cutoff.

## Constitution Check

Pre-research gates PASS. Post-design gates PASS by design; automated implementation/runtime/maintainer verification remains later work. No constitutional amendment is required.

| Principles | Design evidence and later enforcement |
|---|---|
| I/IV: boundaries and simplicity | Same four projects/edges; no new package/context/generic repository. API owns HTTP, JSON and cursor protection. Compiled dependency and source boundary tests. |
| II/III: domain/CQRS | Explicit lifecycle/timing operations; seven named use cases, FluentValidation, plain outcomes. No unused event bus or speculative domain events. |
| V: persistence ownership/integrity | Activities-only sets, named constraints, operation+sequence uniqueness, one non-terminal index, atomic accepted outcome and original-Version comparison. Additive controlled migration. |
| VI/XVI: API/shared errors | Versioned documented interfaces, lowercase additive descriptors, same mapper/responder/IProblemDetailsService, unchanged challenge/forbid/status ownership. |
| VII/IX: offline/reliability | Original occurrence times, durable operation identities/snapshots, contiguous sequences, deterministic conflict categories, no blind replay or false processing job. |
| VIII/X: privacy/operations | Fresh eligibility and owner filtering even for replay; no private payload/SQL/token logging; safe telemetry and protected owner/filter-bound cursors. Durable key configuration is explicit. |
| XI/XII: quality/SDD | Real infrastructure race/transaction/restart tests, A01–A36 traceability, approved spec preserved; this command creates design only. |
| XIII/XIV: governance | Existing stack/pins; proposed ADR-0005 records lifecycle/persistence/replay decisions. Prior ADR statuses unchanged. |

## Project Structure

### Documentation (this feature)

`specs/004-running-activities/{plan.md,research.md,data-model.md,sequences.md,testing-strategy.md,quickstart.md,contracts/openapi.yaml,contracts/behavior.md}`. Original spec/source/checklist remain unchanged. [tasks.md](tasks.md) now contains the dependency-ordered implementation breakdown generated by speckit-tasks.

### Source Code (planned repository changes)

| Path | Responsibility |
|---|---|
| src/Pace.Domain/Activities/ | RunningActivity, ActivityStatus, PauseInterval/current pause state, exact timing/transition result/change-set concepts. No aggregate base or event bus. |
| src/Pace.Application/Athletes/{ICurrentAthleteResolver,CurrentAthleteResolver,CurrentAthleteIdentity}.cs | Public trusted eligibility projection using existing Identity resolver and Athlete repository; no Athlete aggregate change. |
| src/Pace.Application/Activities/StartActivity/ | StartActivityCommand/Validator/Handler. |
| src/Pace.Application/Activities/{PauseActivity,ResumeActivity,FinishActivity,DiscardActivity}/ | Separate commands/validators/handlers with shared typed lifecycle orchestration only where genuinely common. |
| src/Pace.Application/Activities/{GetActivity,GetActivityHistory}/ | Read-only queries/validators/handlers. |
| src/Pace.Application/Activities/ | Focused IActivityRepository/IActivityHistoryReader/IActivityHistoryCursorCodec; plain snapshots, accepted outcomes, operation identity/filter/position records and ActivityErrors. |
| src/Pace.Infrastructure/Activities/ | EfActivityRepository (atomic save/recovery), EfActivityHistoryReader, operation/snapshot persistence adapters. No foreign set queries. |
| src/Pace.Infrastructure/Persistence/Configurations/ | RunningActivityConfiguration, ActivityPauseIntervalConfiguration, ActivityLifecycleOperationConfiguration. |
| src/Pace.Infrastructure/Persistence/PaceDbContext.cs and Migrations/ | Add Activities sets and one AddRunningActivities migration; preserve historical migrations/provider setup. |
| src/Pace.Api/Contracts/Activities/ | Strict StartActivityRequest/LifecycleOperationRequest/ActivityHistoryRequest, ActivityRequestBody/ActivityTimestampParser, explicit ActivityResponse/ActivityHistoryResponse. |
| src/Pace.Api/Activities/ | Success mapper, protected cursor codec/options/key configuration, error-independent header mapping. |
| src/Pace.Api/Endpoints/ActivityEndpoints.cs | Seven thin route declarations, policy/rate/metadata binding; no rule/database access. |
| src/Pace.Api/{Program.cs,Authentication/JwtBearerConfiguration.cs,Authentication/OpenApiSecurity.cs,ErrorHandling/ErrorCatalog.cs,RateLimiting/RateLimitingConfiguration.cs} | Additive registration only; retain existing framework pipeline and writer ownership. |
| tests/Pace.UnitTests/Activities/ | Invariants, timing, eligibility/error propagation, validators, handler/result and replay precedence tests. |
| tests/Pace.IntegrationTests/Activities/ and Infrastructure/ | Actual routes, journal/constraints, two-host races, fault/commit/restart, cursor keys, privacy and generated OpenAPI. Test-only decorators/interceptors. |
| tests/Pace.ArchitectureTests/ | Exact graph and no forbidden module/serialization/persistence coupling. |
| docs/, README.md, docker-compose.yml/.env.example | API/reconciliation/key-ring/rate/migration release documentation. |

**Structure Decision**: Extend current vertical slices with Activities-owned data and an explicit Athletes public contract. Reuse the shared physical context without bypassing module ownership. No production project or foreign entity reference is needed.

## Dependency and integration analysis

ICurrentAthleteResolver composes ICurrentIdentityResolver (already backed by ICurrentActor/IIdentityStore) and IAthleteRepository.FindByOwnerAsync inside Application.Athletes. It returns only `(IdentityId,AthleteId)` or existing identity/profile error. Activity handlers never call another handler or receive full private AthleteDto. Resolution occurs per operation; no cached JWT eligibility. Eligibility is an admission check at request handling, not an invented distributed transaction with account administration.

Add `activities.self` RequireAuthenticatedUser only. Existing signature/issuer/audience/client/lifetime trust and Identity scope policies remain unchanged. No new OAuth scope, provider, token issuance or mobile sign-in flow.

Use existing ErrorKind values and shared semantic `validation_error`422. Append activity_not_found and the specified conflict codes to Api ErrorCatalog. Result failures continue through ApplicationResultMapper and ApiProblemResponder. Custom ActivityResultMapper owns only success statuses/headers and explicit response DTO serialization. GlobalExceptionHandler does not capture ordinary401/403/404/405/429; preserve the existing appropriate handlers/status pages/limiter writer and headers. No double-write path or raw exception mapping by text.

DI keeps scoped resolvers/handlers/repositories and existing context factory; TimeProvider.System remains existing registration and is injectable in tests. Data Protection is a framework API-only dependency; `IActivityHistoryCursorCodec` remains plain. Application contains no JsonElement, IDataProtector, HttpContext, DbContext, ASP.NET result or status integers.

## Lifecycle, time and binding design

Use UTC DateTimeOffset for Activity instants, preserving existing Athlete/Identity timestamp types. Accept microsecond-representable client instants; reject nonzero100ns remainder422 rather than silently changing a request before persistence. Parsing requires explicit Z/offset and a bounded ISO8601 fractional form up to7digits, with the seventh permitted only if zero. Wrong JSON types/unknown or duplicate fields/root-null/missing body use400. Missing required semantic values/invalid timestamp strings/no offset/empty UUID/invalid positive sequence use422; malformed UUID representations use400. Application receives parsed nullable instants and ordinary values, not JSON or regex/HTTP types. Validators emit safe camelCase messages without attempted content.

Use API-local BindAsync readers following SPEC-003 so only application/json is accepted before deserialization; no global serializer or Identity request changes. Initial startedAtUtc maps to the same canonical occurrence concept as lifecycle occurredAtUtc. An operationId in the supplied body is sufficient; Idempotency-Key is not a second required key. No If-Match requirement is added.

New-operation evaluation order: eligibility → owner lookup on identifier routes → structural semantic validation/canonicalization → accepted operation lookup → replay/conflict → new event future tolerance → sequence → state → chronological Domain candidate → conditional save. For start, replay precedes checking existing requested UUID or non-terminal slot; a different start checks UUID collision before slot conflict. Exact replay bypasses time-dependent/new state checks but never authorization. Binding/auth/rate handling precedes the handler as in previous features. contracts/behavior.md pins compound-failure precedence.

Domain methods validate a complete candidate before committing in-memory state. Every actual accepted lifecycle change advances SequenceNumber/Version once and updates server reception metadata once; no replay/read change. Root carries closed pause microseconds and the open interval ID/start (its opening sequence is the last sequence while Paused); Domain emits bounded interval effects. Hydrate from that single root-row snapshot, never a separate root-then-open-child READ COMMITTED pair. Finish/discard closes that interval atomically. Reads compute as of max(observation,last occurrence) without writes; frozen states use finish/discard. Integer arithmetic/flooring policy is detailed in data-model.md.

## Transaction, replay and race algorithm

The Application handler prepares an immutable `AcceptedOperation` candidate with trusted identity, typed semantic tuple, original Version for mutations, domain change set and typed snapshot. Repository returns only after commit or classified recovery; no endpoint orchestrates transactions.

1. Fresh operation context; begin READ COMMITTED transaction. Attach only Activities-owned root/interval effects; inserts use client activity UUID and trusted AthleteId.
2. Changed update compares Id and original Version (owner was already obtained by trusted owner lookup). Mark only lifecycle fields/duration summary/sequence/version/reception; never owner/id/start/creation. Add or close only the affected pause interval.
3. Insert accepted operation row with identity+operation PK, unique activity+sequence, immutable semantic tuple, audit flag and typed snapshot serialized by Infrastructure. Save once, commit once; publish no result or external event beforehand.
4. If a root DbUpdateConcurrencyException or specifically named23505 occurs (activity PK/non-terminal index, operation PK/sequence index, and ux_activity_pause_intervals_open or ux_activity_pause_intervals_opened_sequence), allow the transaction/context to dispose completely before classification. Fresh context re-reads the scoped accepted operation **first**. Exact tuple returns original outcome with IsReplay; same key/different tuple returns idempotency_conflict.
5. With no accepted operation: start requested UUID collision → activity_identifier_conflict; named non-terminal slot violation → active_activity_exists. For a mutation that passed next-sequence preflight, original-Version, unique-sequence or named pause-index save races → activity_concurrency_conflict. Preflight stale/gap errors retain activity_sequence_conflict/activity_sequence_gap respectively.
6. Unknown constraints/check failures remain internal_error500. Missing durable evidence after an otherwise impossible operation-key conflict is unexpected, not guessed to be success. Recognized Npgsql transient failures/known EF wrappers map service_unavailable503. No general recursive exception guessing, execution retries or reapplying candidates.
7. Cancellation propagates and existing response-abort ownership applies. Losing a commit acknowledgment does not prove rollback; a retry with the same identifier later recovers an accepted outcome if one committed. No compensating delete or automatic replay occurs.

Recovery queries classify immutable committed facts; they never mutate another activity or return a foreign owner's record. Unique insertion is the final arbiter even if availability checks raced. No process-local activity lock, distributed lock, new lease table or serializable retry loop.

## History and cursor protection

Owner-filter every query independently of the cursor. Use UTC date interval [from,to), optional exact canonical status, defaults20/max100, order `(started_at_utc DESC,id DESC)` and row-value keyset `< (lastStart,lastId)`. Npgsql tuple translation or parameterized SQL remains wholly Infrastructure-local. Fetch limit+1, return at most limit, derive cursor from the last returned item only when another item exists. Root summary/open-start is enough to calculate snapshots; no closed-pause/journal load per item.

Version1 protected cursor payload contains IdentityId/AthleteId, normalized status/from/to and last start/id. Limit is not bound because changing page size is allowed. Use DataProtection purpose `Pace.Activities.HistoryCursor.v1`, stable environment-specific ApplicationName and ordinary protected payload (no invented expiration). Reject raw cursors exceeding4096bytes as invalid_request400 before decoding; version/shape/precision/owner/filter/decryption failures within that limit become safe cursor-field validation_error422, never raw decryption details or500. Replayed pages under stable data remain deterministic; no snapshot promise while records mutate.

Production key-ring path must be durable/shared across replicas, outside source/image layers, permissions restricted and protected at rest. Reference configuration uses a mounted X.509 protection certificate and secret-provided password; use framework certificate loading and validate these options in Production. Development can use the standard local persisted Data Protection ring; tests inject one temporary shared key ring/application discriminator across two hosts. Cursors do not expire. Retain required key-ring entries and configure active plus previous private-key certificates through ProtectKeysWithCertificate/UnprotectKeysWithAnyCertificate; historical decryption certificates may be expired and must remain readable/private-key capable. This is an explicit production deployment configuration delta; update Production test factories to provide disposable key configuration rather than weaken validation. No key, certificate or password is committed/generated in this planning phase.

Planned configuration:

| Setting | Default / requirement |
|---|---|
| RateLimiting:ActivityMutationPermits | 600 per issuer+subject per shared activity-mutation window, configurable positive |
| RateLimiting:ActivityReadPermits | 120 per issuer+subject per activity read window, configurable positive |
| RateLimiting:WindowSeconds | Existing60, shared configured positive setting |
| Activities:Cursor:KeyRingPath | Required durable shared mounted directory in Production |
| Activities:Cursor:ApplicationName | Stable `PACE.<environment>` across replicas; distinct environments |
| Activities:Cursor:ProtectionCertificatePath | Required approved mounted protection certificate in reference Production deployment |
| Activities:Cursor:ProtectionCertificatePassword | Secret provider only if certificate requires it; never logs/examples |
| Activities:Cursor:PreviousDecryptionCertificates:{index}:Path / Password | Retained prior private-key certificates and secret passwords for key-ring decryption during/after rotation |

Activity mutations share their own600/minute zero-queue policy, including retries; detail/history share their own120/minute read policy. Both reuse issuer+subject partition and shared429/Retry-After writer. Keep Identity/Athlete limits and health bypass unchanged. Offline clients back off then retry the same operation; no unbounded burst exemption or distributed-limit claim.

## Testing and delivery checkpoints

| Checkpoint | Independent outcome / required evidence |
|---|---|
| Baseline/public resolver/errors | Fresh baseline, scoped eligibility tests, shared errors and architecture preservation |
| Domain/time model | Complete state table, pause closure, exact fractional arithmetic, future/long-gap policy, atomic candidates |
| Start + durable receipt | Client UUID/start201/replay200, one non-terminal row, two-host20-start/20-retry races, commit-uncertainty recovery |
| Pause/resume/finish/discard | Sequential offline chain, immutable accepted outcomes, valid/invalid transitions, finish202 pending, discard frees slot |
| Read/history/cursors | Private write-free current details,105-row traversal/ties/filters, fresh-host shared-key cursors, invalid token privacy |
| Full compatibility/release docs | All A01–A36 tests, error/media/rate/header/trace cases, Release/all suites, reviewed additive SQL/model, real ADR state |

Use testing-strategy.md to generate dependency-ordered tasks later. Tests precede implementation in each slice; no production route ships before its ownership/error/durable retry protections. This planning command does not run tests or claim that any new endpoint exists.

## Deployment and compatibility

Generate AddRunningActivities with Infrastructure as both project/startup-project through the existing design-time factory. Review idempotent SQL and apply explicitly before enabling the new binary/routes. Preserve all three historical migrations and PostGIS; never migrate during API startup. Mount shared durable cursor keys and protection certificate before deployment. Binary rollback retains the additive activity/journal data; dropping accepted history is separately authorized destructive work.

Existing auth/scopes and prior endpoint status contracts are unchanged when new deployment configuration is supplied. Do not modify the Athlete aggregate, expose foreign owner IDs or reinterpret old athlete ETags. Production TLS/encryption, retention/deletion and backup/restore remain constitutional release prerequisites. No migration is applied and no certificate/account is created during this phase.

## Complexity Tracking

No constitutional violation is introduced. The small concrete repositories represent actual aggregate/read needs. Durable operation snapshots are necessary for safe offline retries; one open pause summary bounds mutation work. A protected shared-key cursor is necessary for the specified privacy/tamper/restart behavior. EF handles unit-of-work semantics; no extra general framework, external bus or speculative domain event consumer is justified.

## Outputs and post-design review

[research.md](research.md), [data-model.md](data-model.md), [API contract](contracts/openapi.yaml), [behavior contract](contracts/behavior.md), [sequences.md](sequences.md), [testing strategy](testing-strategy.md), [quickstart.md](quickstart.md) and [proposed ADR-0005](../../docs/adr/0005-activity-lifecycle-replay.md). All design unknowns resolved. Design-level constitution gates pass; implementation checks, operational key provisioning and maintainer ADR acceptance are not fabricated.

### Design validation evidence

Document checks passed: seven unique OpenAPI operations, twelve explicit public ActivityResponse fields,107 resolved internal schema/response references and36 acceptance mappings. No unresolved template/clarification marker remains in generated design artifacts. Read-only review resolved pause-index race ordering, consistent root/open-pause hydration and actual prior-certificate decryption during rotation. These are document checks, not executed production/tests/migrations. No extension hooks are registered (`.specify/extensions.yml` absent); no tasks.md was generated during planning; the subsequent speckit-tasks workflow now supplies it.
