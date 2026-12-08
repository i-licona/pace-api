# ADR-0004: Athlete profile ownership, partial updates and concurrency

**Status**: Proposed
**Date**: 2026-11-28
**Decision owner**: PACE maintainers

## Context and constraints

SPEC-003 adds private athlete profiles to the existing Clean Architecture solution. SPEC-002 exposes validated external actor claims and an Identity persistence port but no active-local-user-id resolver. The approved feature requires one profile per local identity, normalized username uniqueness, explicit null clearing and exact-revision edits. Existing authentication/shared error contracts must remain unchanged, including the accepted lowercase-code clarification.

## Decision

Add an Identity-owned Application resolver composing existing actor/store contracts; Athlete use cases consume only its eligible owner Guid. Store athletes.athletes through a focused Infrastructure repository in the existing context, with restricted metadata FK to identity.users, named owner/username unique constraints, canonical ASCII checks and unconstrained numeric plus range/scale checks that reject excess precision without rounding.

Use API-only typed property-presence conversion and transport-free Application changes. Domain validates a complete candidate and changes version/time once only for real mutation. EF Guid Version concurrency protects writes; no-op requests perform a final conditional owner/version locked read without changing data. Quoted strong ETags represent only random revision values. Require one exact tag: missing428, malformed/list/wildcard400, weak/nonmatching412. Multiple/wildcard tags are a documented narrower API policy, not invalid HTTP syntax generally.

Reuse the existing centralized result mapper/responder/writer; append athlete error descriptors and precondition categories. Athlete semantic validation422 is additive; Identity validation400 and authentication codes remain unchanged. No new auth scopes/provider changes, production package/project, middleware, generic repository or domain-event bus.

## Alternatives considered

Direct Identity table/claims access violates ownership or leaks authentication into use cases. Nullable request properties alone cannot represent clear versus omission; JSON Patch adds unnecessary operation/path complexity. Last-write-wins or blind retries lose edits; provider-specific xmin couples the domain unnecessarily. Fixed-scale numeric columns can round before validation. No-op version increments violate the accepted specification.

## Consequences

The identity resolver adds one local eligibility lookup per operation. The shared database FK creates explicit schema coupling while keeping behavior behind module contracts. Concurrency/uniqueness must be tested against real PostgreSQL; the limited no-op transaction may briefly lock a single row. Clients must retain opaque ETags, reconcile uncertain writes and handle typed errors. Physical data stays private with no history/public search. Migrations remain additive and explicitly deployed; runtime acceptance is recorded in SPEC-003 quickstart; maintainer review remains pending.

## Affected specifications

[SPEC-003 plan](../../specs/003-athlete-profile/plan.md), with SPEC-001 foundation and SPEC-002 authentication/error success contracts preserved. This ADR does not accept or modify previous Proposed ADRs and does not change previous ADR statuses.

## Implementation review — 2026-11-30

Implementation matches the decision: existing context and dependency graph, Identity-owned resolver, strict local field-presence adapters, GUID version comparison and conditional no-op locking, additive named PostgreSQL constraints and shared error writer. Insert uniqueness recovery additionally rechecks the owner in a fresh context so same-owner/same-name races return athlete_already_exists consistently with SPEC-003. Display-name request schemas describe the post-trim limit instead of imposing a conflicting raw-length cap.

Automated implementation verification is recorded in [SPEC-003 quickstart](../../specs/003-athlete-profile/quickstart.md). **Status remains Proposed: maintainer acceptance has not been supplied.** This records implementation review by Codex, not an approval by PACE maintainers. ADR-0002 and ADR-0003 retain their prior states. Deployment, migration approval and production privacy/backup policy remain separate release decisions.
