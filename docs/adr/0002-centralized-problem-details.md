# ADR-0002: Centralize HTTP failures through Problem Details

**Status**: Proposed
**Date**: 2026-11-11
**Decision owner**: PACE maintainers

## Context and constraints

SPEC-001 has a global handler and status pages but lacks stable codes and complete nonexception error coverage. Constitution VI/XVI and SPEC-002 require one HTTP error contract, including the accepted readiness 503 change.

## Decision

Keep all HTTP mapping in Pace.Api. Use AddExceptionHandler/UseExceptionHandler, AddProblemDetails/IProblemDetailsService, one custom JSON writer and explicit response ownership. Delegate challenge/forbid before writing; use status pages for bodyless statuses and the shared responder directly for readiness 503.

## Alternatives considered

Endpoint-specific Results.Problem and custom catch middleware duplicate ownership. Treating every error as an exception misses auth/routing/rate-limit outcomes. Retaining the old readiness error body contradicts the accepted clarification.

## Consequences

Application/Domain remain transport-independent. The readiness error payload is a documented SPEC-001 contract change. Custom writer behavior and no-retry abort semantics require integration tests; successful operational payloads stay unchanged.

## Affected specifications

[SPEC-002 design](../../specs/002-identity-error-handling/plan.md); SPEC-001 solution foundation remains in place. Acceptance is pending implementation-design review; no production changes are made by this ADR.

## Implementation review — 2026-11-22

The implemented layer boundaries, response ownership and identity trust/transaction design were compared with this decision. Automated verification is recorded in SPEC-002 quickstart.md. Status remains Proposed: no maintainer acceptance has been recorded by this implementation run.
