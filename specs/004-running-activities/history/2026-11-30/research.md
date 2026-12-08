# SPEC-004 research and decisions

**Date**: 2026-11-30. Design research only; no implementation or runtime certification. All technical unknowns are resolved below. The accepted specification and its original input remain unchanged.

## R1 — Approved current-athlete boundary

**Decision**: Add `Application.Athletes.ICurrentAthleteResolver` returning `Result<CurrentAthleteIdentity>` containing IdentityId and AthleteId. Its implementation in Athletes composes existing ICurrentIdentityResolver and IAthleteRepository.FindByOwnerAsync. Activities consumes this contract, never a handler, full AthleteDto, claims or foreign persistence sets. Missing profile propagates athlete_not_found404; Identity failures stay unchanged.
**Rationale**: Ownership uses AthleteId while retry scope uses IdentityId. Both must come from trusted existing contracts; neither comes from a request.
**Alternatives considered**: Calling GetCurrentAthleteHandler couples use cases; direct foreign-table joins bypass module ownership; deriving identity from token subject is invalid. No separate context, new authentication system or scopes are needed.

## R2 — Server-enforced single non-terminal activity

**Decision**: A named partial unique index on athlete_id where status is InProgress, Paused or Processing. Friendly prechecks improve errors; the index decides concurrent starts across hosts. Completed/Discarded do not occupy the slot. Processing remains blocking until the future processing feature; no worker, auto-completion or Processing discard shortcut is added.
**Rationale**: Implements the user's explicit one-run-at-a-time confirmation independently of process-local locks.
**Alternatives considered**: In-memory locks fail across instances; excluding Processing contradicts the confirmed policy; serializable transactions or advisory locks add unnecessary replay/lock complexity.
**Source**: [PostgreSQL18 partial indexes](https://www.postgresql.org/docs/18/indexes-partial.html).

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

**Decision**: Keep the existing four projects, packages, context factory, trust validation, error writer/service and tests. Add activities.self RequireAuthenticatedUser only and additive lowercase error descriptors. Use API-local strict BindAsync contracts to reject unsupported media before parsing. Add named activity policies and deployment configuration for durable cursor keys. No new production NuGet package, broker, worker, processing job or domain-event bus.
**Rationale**: Required behaviors fit existing boundaries and framework capabilities. An accepted-operation journal is durable local history, not an externally published event stream; no domain events without a consumer are required.
**Alternatives considered**: New middleware/error serializer or auth flow would regress established single-response semantics. Production cursor key configuration is an explicit deployment delta, not an OIDC change.
