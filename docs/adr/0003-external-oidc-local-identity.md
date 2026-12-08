# ADR-0003: Use external OIDC with local PostgreSQL identity

**Status**: Proposed
**Date**: 2026-11-11
**Decision owner**: PACE maintainers

## Context and constraints

PACE needs trusted mobile identity without owning password/token issuance. The existing solution uses EF Core and PostgreSQL/PostGIS, and CQRS prohibits creating identity records during a read.

## Decision

Use configurable standard JWT Bearer discovery/JWKS with Keycloak as reference provider, native Authorization Code + S256 PKCE, explicit audience/client/token-profile/scope checks. Store only local User and ExternalIdentity in the existing context; explicit registration is atomic and convergent on issuer+subject.

## Alternatives considered

Custom credentials/token issuance add security ownership; provider SDK coupling reduces portability. Email matching is not stable identity. Just-in-time creation in GET/auth violates query boundaries; a separate database or generic repository adds unnecessary complexity.

## Consequences

External provider configuration is an operational dependency. Local users persist no credentials/tokens. JWT validation does not promise immediate provider logout revocation. Additive migration and concurrent uniqueness recovery require real PostgreSQL tests; provider changes require verified token-claim profiles.

## Affected specifications

[SPEC-002 design](../../specs/002-identity-error-handling/plan.md); SPEC-001 solution foundation remains in place. Acceptance is pending implementation-design review; no production changes are made by this ADR.

## Implementation review — 2026-11-22

The implemented layer boundaries, response ownership and identity trust/transaction design were compared with this decision. Automated verification is recorded in SPEC-002 quickstart.md. Status remains Proposed: no maintainer acceptance has been recorded by this implementation run.
