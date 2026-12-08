# Architecture Decision Records

Record decisions that materially affect architecture, persistence, authentication, deployment topology, or public contracts as individual ADRs in this directory.

## Record Format

Each ADR uses a zero-padded sequence and a concise decision name, for example `0002-postgresql-migration-policy.md`. Include:

1. Status (`Proposed`, `Accepted`, `Superseded`, or `Deprecated`).
2. Date and decision owner.
3. Context and constraints.
4. Decision.
5. Alternatives considered.
6. Consequences and affected specifications.

Accepted decisions are immutable history. If a decision changes, add a new ADR that supersedes the older one instead of rewriting its outcome.

## Accepted Decisions

- [ADR-0001: Use Pace.* Production Project Names](0001-pace-project-naming.md)

## Proposed Decisions

- [ADR-0002: Centralized Problem Details](0002-centralized-problem-details.md)
- [ADR-0003: External OIDC and local identity](0003-external-oidc-local-identity.md)

- [ADR-0004: Athlete profile ownership, partial updates and concurrency](0004-athlete-profile-consistency.md) (Proposed; implementation reviewed 2026-11-30, maintainer acceptance pending)

- [ADR-0005: Activity lifecycle, durable replay and single active ownership](0005-activity-lifecycle-replay.md) (Proposed; revised policy implementation reviewed2026-12-03, maintainer acceptance pending)

- [ADR-0006: Atomic GPS ingestion, cross-module eligibility and bounded synchronization](0006-tracking-ingestion-consistency.md) (Proposed; design2026-12-03, implementation verification and maintainer acceptance pending)
