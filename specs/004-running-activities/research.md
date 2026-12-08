# SPEC-004 research and decisions

**Date**: 2026-12-03. Revised planning research against the current implementation and revised specification. Two read-only research agents reviewed persistence/rollout and application/contracts/tests. All design questions below are resolved; no runtime tests or migrations were executed. Prior research is archived under history/2026-11-30.

## R1 — Approved current-athlete boundary

**Decision**: Reuse existing `Application.Athletes.ICurrentAthleteResolver` returning `Result<CurrentAthleteIdentity>` containing IdentityId and AthleteId. Its implementation in Athletes composes existing ICurrentIdentityResolver and IAthleteRepository.FindByOwnerAsync. Activities consumes this contract, never a handler, full AthleteDto, claims or foreign persistence sets. Missing profile propagates athlete_not_found404; Identity failures stay unchanged.
**Rationale**: Ownership uses AthleteId while retry scope uses IdentityId. Both must come from trusted existing contracts; neither comes from a request.
**Alternatives considered**: Calling GetCurrentAthleteHandler couples use cases; direct foreign-table joins bypass module ownership; deriving identity from token subject is invalid. No separate context, new authentication system or scopes are needed.

## R2 — Single active activity, independent pending processing

**Decision**: Rename the existing internal query HasNonTerminalAsync to HasActiveAsync and filter only InProgress/Paused. Narrow the partial unique index to the same two states, retaining its legacy physical name ux_running_activities_nonterminal_athlete. Processing/Completed/Discarded do not consume the active slot. Existing Domain transition and frozen outcome behavior is reused.
**Rationale**: The latest user source supersedes the earlier clarification. Pending processing is independent of recording another run. The stable physical name avoids unnecessary changes to exact save-conflict classification; the clarified Application name prevents continued conceptual confusion.
**Alternatives considered**: Keeping Processing in the predicate contradicts revised FR-005. Only changing application prechecks still fails at the old index. Renaming the physical index adds recovery/mixed-version churn without strengthening the invariant. A new domain policy abstraction, process lock or distributed lease is unnecessary.
**Source**: PostgreSQL partial uniqueness constrains only matching rows: [PostgreSQL18 partial indexes](https://www.postgresql.org/docs/18/indexes-partial.html).

## R3 — Durable journal and typed semantic identity

**Decision**: Accepted operations are unique by (identity_id, operation_id), positions by (activity_id, sequence_number). Compare a versioned typed tuple of activity UUID, action, sequence and normalized UTC occurrence. Store the tuple and the immutable accepted response snapshot; no hash is needed to prove semantic equality. Reordered JSON, UUID lexical case and equivalent offsets do not create different requests. No accepted fact/outcome expires in this MVP, and there is no accepted-record cleanup worker.
**Rationale**: An operation UUID is not an authorization token. Durable accepted facts distinguish exact retries from reused identifiers and preserve original outcomes after later transitions/restart.
**Alternatives considered**: Raw JSON hashing misclassifies lexical differences; a hash alone is weaker than comparing the small exact tuple; expiring response-only caches permits unsafe late retries. A second mandatory Idempotency-Key header would duplicate the supplied operationId contract.

## R4 — Atomic candidate save with classified recovery

**Decision**: Handler validates new operations and invokes Domain before persistence. Repository receives a complete candidate/change set and operation receipt, owns one operation-local context and explicit short READ COMMITTED transaction, executes one SaveChanges and commits all effects. Version is a Guid EF concurrency token; original Version is compared on updates. After a known unique/concurrency race, dispose the failed context/transaction and look up the accepted scoped operation first in a fresh context. Matching tuple replays; changed tuple conflicts. Otherwise classify only exact known constraint/category. Never reload and reapply.
**Rationale**: Accepted state and retry evidence must be inseparable. EF update conflicts and sequence23505 can represent the same race; recovery makes their save-time result consistently activity_concurrency_conflict rather than depending on command order.
**Alternatives considered**: Multiple independent saves leave orphans; a general unit-of-work/generic repository duplicates EF; blind execution retries defeat device reconciliation. An unknown commit acknowledgment means uncertain outcome, not proven rollback: retry the same operation identity later.
**Sources**: [EF concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency), [EF transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions).

## R5 — Exact accepted timing at database resolution

**Decision**: Domain uses UTC DateTimeOffset. Accept client instants exactly representable in microseconds (`UtcTicks % 10 == 0`); reject nonzero finer precision422, never round it. A seventh fractional zero is equivalent, not rejected by digit count. Normalize offsets before semantic comparison. Server reception/observation clocks are truncated to microseconds. Future tolerance5minutes, no offline-age cutoff, and accepted gaps over24hours receive a durable flag. Chronology is nondecreasing; same-time events are legal.
**Rationale**: PostgreSQL/Npgsql timestamps preserve microseconds while .NET supports100ns ticks. Silent provider truncation would make replay identity and fractional duration calculations disagree after reload. This is a specified transport/persistence precision boundary consistent with the source's subsecond requirement.
**Alternatives considered**: Silent rounding corrupts identity; storing parallel100ns tick columns adds redundant representations for no required100ns use case; replacing client time with reception breaks offline recording.
**Sources**: [PostgreSQL datetime](https://www.postgresql.org/docs/18/datatype-datetime.html), [Npgsql datetime mapping](https://www.npgsql.org/doc/types/datetime.html).

## R6 — Small aggregate and pause change sets

**Decision**: Load the root plus at most its one open pause, not its entire journal/closed-pause history. Root retains exact accumulated closed-pause microseconds, the open pause's identifier/start and last accepted occurrence. Explicit Domain operations return the root candidate and create/close interval effects. Closed intervals and the accepted journal remain durable audit records. Store accepted duration snapshots at lifecycle boundaries; calculate live read durations without writes.
**Rationale**: Aggregate consistency does not require an unbounded loaded history. Monotone accepted occurrence plus one open pause and a version-conditional root save prevents overlaps in accepted operations. Root/interval changes commit together. Hydrate current pause from the root ID/start/last sequence in one root-row snapshot; separate root-then-child READ COMMITTED reads can assemble inconsistent state and are prohibited. Named open-pause/opened-sequence unique races also recover the scoped accepted outcome before conflict classification.
**Alternatives considered**: Loading every past operation grows work per mutation; reconstructing from an in-memory-only history loses durability; a new event-sourcing framework is unnecessary. No btree_gist extension is needed; do not claim arbitrary direct SQL cannot manufacture overlapping closed rows—the domain/transaction boundary protects application writes.

## R7 — Stable snapshots without misleading HTTP validators

**Decision**: Mutation snapshots are calculated at accepted occurrence. Exact replay returns the frozen original snapshot with `Idempotency-Replayed:true`, rather than recomputing current state. First start201/replayed start200; pause/resume/discard200; finish202 on first/replay. All private success/errors are no-store. EF Version stays internal; Activity does not require If-Match or expose ETag.
**Rationale**: An ongoing GET can have different durations/calculatedAt while the aggregate version stays unchanged. Copying the Athlete strong ETag would incorrectly assign one validator to different representations. Mobile offline operations already carry exact sequence positions.
**Alternatives considered**: Recomputing replay loses original outcome semantics; replay-before-authorization leaks private data; adding per-event server revision fetching impedes offline chains. Existing Athlete ETag/412/428 behavior is preserved.

## R8 — Keyset history and protected cursor

**Decision**: Query by owner with optional status/date filters, order StartedAtUtc DESC then PostgreSQL UUID DESC, fetch limit+1, and continue by a tuple comparison. Expose a plain Application cursor port; implement it in Api with framework Data Protection. Protected version1 payload binds IdentityId/AthleteId, normalized filters and last row key; limit is deliberately not bound. Maximum token size4096bytes; invalid/cross-owner/filter-mismatched tokens are safe cursor-field422. No expiry is introduced.
**Rationale**: Keyset traversal meets stable-data no-duplicate/no-omission guarantees. Tokens need integrity and privacy, durable shared keys and a stable environment-specific application discriminator. Active encryption uses ProtectKeysWithCertificate; current and prior configured private-key certificates are supplied through UnprotectKeysWithAnyCertificate, not merely retained as unused files. Validate rotation on a fresh host with old-key and new-key cursors. Do not assume .NET Guid.CompareTo has PostgreSQL UUID ordering.
**Alternatives considered**: Offset pagination is vulnerable to shifts; plain base64 permits tampering; ephemeral process keys break fresh-host traversal; Redis/new key-store packages add an excluded dependency.
**Sources**: [EF pagination](https://learn.microsoft.com/en-us/ef/core/querying/pagination), [Npgsql row comparisons](https://www.npgsql.org/efcore/mapping/translations.html#row-value-comparisons), [Data Protection configuration](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0), [prior-certificate decryption API](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.dataprotection.dataprotectionbuilderextensions.unprotectkeyswithanycertificate?view=aspnetcore-10.0).

## R9 — Compatibility and framework reuse

**Decision**: Keep the existing four projects, packages, context factory, trust validation, error writer/service and tests. Retain existing activities.self RequireAuthenticatedUser and established lowercase error descriptors. Use API-local strict BindAsync contracts to reject unsupported media before parsing. Retain named activity policies and existing deployment configuration for durable cursor keys. No new production NuGet package, broker, worker, processing job or domain-event bus.
**Rationale**: Required behaviors fit existing boundaries and framework capabilities. An accepted-operation journal is durable local history, not an externally published event stream; no domain events without a consumer are required.
**Alternatives considered**: New middleware/error serializer or auth flow would regress established single-response semantics. Production cursor key configuration is an explicit deployment delta, not an OIDC change.


## R10 — Additive, transactional index replacement

**Decision**: Plan AllowMultipleProcessingActivities after20261201045341_AddRunningActivities. Preserve four historical migrations; modify current mapping/snapshot and generate one new migration that transactionally replaces the same named index with the narrowed predicate. No table/row/receipt rewrite. Use ordinary index DDL, not CONCURRENTLY; schedule a write-drained controlled migration and deploy all revised hosts before resuming activity writes.
**Rationale**: Previously valid data already meets the narrower invariant. PostgreSQL regular index creation can run inside a transaction, and normal index dropping obtains a table lock; ordinary drop/create inside the same transaction avoids publishing an unprotected interval. This is an MVP maintenance-window design, not a zero-downtime claim.
**Alternatives considered**: Editing AddRunningActivities only helps fresh databases and falsifies existing migration history. Leaving the old index alongside the new one still blocks Processing starts. CONCURRENTLY is not allowed in a transaction block and introduces extra recovery/invalid-index concerns unnecessary for the chosen deployment contract.
**Sources**: [PostgreSQL18 CREATE INDEX](https://www.postgresql.org/docs/18/sql-createindex.html), [DROP INDEX](https://www.postgresql.org/docs/18/sql-dropindex.html).

## R11 — Honest race and commit-uncertainty outcomes

**Decision**: Preserve receipt-first recovery, original-Version atomic saves and no automatic reapply. A start observing an active run before Finish commits may409; a fresh start after Finish may201. The index still arbitrates competing new starts across hosts. Extend existing Start-only before/after-commit fault tests to Finish: post-commit uncertainty may return503 yet permit a new run, followed by exact old Finish replay202 on another host without changing the new run.
**Rationale**: PostgreSQL uniqueness checks account for concurrent uncommitted conflicting entries and recheck their outcomes. Application availability checks are advisory snapshots, not promises about future commits. Uncertain acknowledgment is not evidence of rollback.
**Alternatives considered**: Always succeeding overlapping finish/start requires queue/retry behavior absent from the contract. Treating every503 as rollback or re-running the domain transition corrupts accepted history. Deleting or completing Processing to unblock starts changes the wrong aggregate and invents processing.
**Source**: [PostgreSQL18 index uniqueness checks](https://www.postgresql.org/docs/18/index-unique-checks.html). Existing repository/coordinator and real-commit fault fixtures are local evidence of the retained algorithm, not evidence this revised scenario has executed.

## R12 — Conditional reversal, stable HTTP and bounded revision scope

**Decision**: Keep the same seven routes, DTOs, response statuses/headers, error codes, cursor/outcome versions, OIDC/PKCE and600/120 rate defaults. Only policy descriptions and superseded tests change. Prefer roll-forward recovery; Down is permitted only where the old broader uniqueness still holds. Refuse reversal non-destructively if an athlete has multiple Processing or Processing plus an active run. New rules impose no cross-run chronology or Processing-count cap.
**Rationale**: New valid histories need not satisfy the old product rule. A stricter index cannot be promised to rebuild over those histories; transaction rollback must preserve the current index/data on failure. Authentication, idempotency, global error handling and cursor encryption already meet unchanged requirements.
**Alternatives considered**: Force-deleting/discarding/completing rows to roll back violates accepted facts. Changing endpoint versions or snapshot decoders is unnecessary because wire structures remain identical. Pretending295 historic passes certify the revision skips the directly changed acceptance cases.
**Evidence**: Existing code/tests/contracts inspected read-only. ActivityLifecycleEndpointTests currently expects post-finish409; ActivityPersistenceTests pins the old predicate; ActivityFinalAcceptanceTests pins migration count4; race decorators/fakes implement the old port. All require targeted updates plus fresh full-suite execution in implementation. See testing-strategy.md R01–R12.
