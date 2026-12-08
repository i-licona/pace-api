# SPEC-003 research and decisions

**Date**: 2026-11-28. No unresolved technical clarification remains. This is a design record, not evidence that production code or tests were executed.

## R1 — Resolve active internal identity through the existing module

**Decision**: Add Application.Identity ICurrentIdentityResolver/CurrentIdentityResolver composing ICurrentActor and IIdentityStore.FindAsync, returning Result<Guid>. Athlete handlers depend only on that public identity contract.
**Rationale**: Current actor has issuer/subject only; the existing store already resolves active local identities and supplies stable known errors. This avoids fake subject-to-Guid conversion, private Identity table reads and handler-to-handler coupling.
**Alternatives considered**: JWT claims expansion changes authentication; direct DbContext access violates ownership; GET-driven registration violates read semantics. No new scopes are required by the approved authenticated-active-owner model.

## R2 — Typed partial updates without JSON Patch

**Decision**: API-specific OptionalField converter distinguishes omitted/present-null/value, then maps to transport-free FieldChange<T>. Explicit null unit/required fields is invalid; null measurements clear.
**Rationale**: Nullable properties alone cannot distinguish omission from clear. Request strings for unit names let semantic invalid units produce the required422 rather than serializer400. Duplicate/unknown properties are rejected locally, not via global options.
**Alternatives considered**: JSON Patch adds paths/operations and dependencies; dictionaries/JsonElement in Application leak serialization details; treating null as omitted prevents clearing.
**Source**: [System.Text.Json converter/null handling](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/converters-how-to).

## R3 — Application-managed GUID revision

**Decision**: Domain Guid Version regenerated once per real aggregate change; EF marks it a concurrency token and compares the original value on update. Preserve state/time/version on no-op; repository does a final owner/version conditional locked read in that path.
**Rationale**: EF's original-token comparison prevents lost writes. A candidate's modified token is not its original token. A GUID avoids coupling Domain to a PostgreSQL system column. Conditional no-op verification is a bounded read transaction, not an alternate mutation/concurrency protocol.
**Alternatives considered**: Last-write-wins loses edits; xmin couples revision handling to provider internals; regenerating on every no-op violates spec; blind retry defeats the client's precondition.
**Source**: [EF concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency).

## R4 — Exact precondition representation

**Decision**: Quoted canonical `"athlete-<lowercase Guid N>"` ETags; ordinal strong comparison; one tag accepted. Missing428, malformed/empty/unsupported wildcard or list400, weak or nonmatching tag412. Use framework parsing, map plain revision state to Application.
**Rationale**: The product requires an exact known revision, so wildcard cannot bypass it. HTTP generally permits lists/wildcards; rejecting them is a documented API restriction, not a claim that the RFC syntax is malformed. Weak tags never strongly match.
**Alternatives considered**: Accepting `*` defeats precise revision gating; permissive Guid parsing admits alternate spellings of opaque validators. Full list support is unnecessary for the single-profile mobile contract.
**Source**: [RFC9110 If-Match](https://www.rfc-editor.org/rfc/rfc9110.html#name-if-match).

## R5 — Reject excessive measurement scale without database rounding

**Decision**: Unconstrained PostgreSQL numeric plus nullable range and scale<=2 checks, matching Domain/Application decimal-scale validation. Reject scale3 even if the third digit is zero; no quantization/rounding. Range limits bound effective total precision to at most five digits and two fractional digits.
**Rationale**: A fixed-scale numeric typmod may coerce a value before constraints see it. A CHECK on unconstrained numeric can reject that input instead. Boundary/scale agreement is tested through both normal use cases and direct persistence.
**Alternatives considered**: numeric(5,2) can silently round; binary floating point is not appropriate for exact decimal validation. Runtime configuration of domain measurement ranges is unnecessary: the spec permits explicit rule revision.
**Source**: [PostgreSQL18 numeric coercion](https://www.postgresql.org/docs/18/datatype-numeric.html).

## R6 — Store one athlete aggregate with independent uniqueness

**Decision**: Own athletes.athletes in existing context; named unique owner and canonical-username constraints, lower-ASCII check/C collation and restricted FK to identity.users. Friendly prechecks plus exact named23505 translation.
**Rationale**: Database constraints win races; no extra username registry/history is required. FK metadata in Infrastructure does not permit cross-module queries.
**Alternatives considered**: Case-insensitive extension/citext adds no value for already normalized ASCII; generic repositories, separate databases and distributed locks add complexity. No public profile search/linking is introduced.

## R7 — Additive shared error contract

**Decision**: New athlete business codes in lowercase, semantic validation422, profile revision412/428; retain SPEC-002 shared codes and identity validation400. Reuse responder, result mapper, writers, challenge/forbid and status infrastructure.
**Rationale**: This is the user's accepted option A. HTTP mappings remain in Api; expected application rejections stay typed results.
**Alternatives considered**: Uppercase athlete aliases conflict with the accepted policy; globally switching Validation to422 breaks Identity; a new middleware duplicates ownership.

## R8 — Private, minimal surface and no new dependencies

**Decision**: Three versioned routes; current-owner retrieval/update only; ETag on successful responses and no-store for private data. Existing trusted Bearer authentication plus active-local-owner check, no new scopes/provider migration. Additive migration and proposed ADR-0004 only.
**Rationale**: Meets the supplied MVP without premature activities/social/history/account workflows. Native mobile requires no new browser CORS policy. Exact deployed capacity/privacy lifecycle remain release inputs.
**Alternatives considered**: Public profile-by-id endpoint would widen privacy scope; changing Identity display name during athlete updates duplicates ownership; a new aggregate base/event bus lacks a consumer.
