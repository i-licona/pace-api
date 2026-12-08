# ADR-0001: Use Pace.* Production Project Names

- **Status:** Accepted
- **Date:** 2026-11-04
- **Decision owners:** PACE project owner
- **Related specification:** [SPEC-001 plan](../../specs/001-pace-backend-foundation/plan.md)

## Context

The active constitution initially required the four production projects to use the `LL.Pace.*` prefix. The approved SPEC-001 implementation request explicitly requires `Pace.Domain`, `Pace.Application`, `Pace.Infrastructure`, and `Pace.Api`. The naming mismatch prevents the plan from passing the constitutional gate.

## Decision

Use `Pace.*` as the required name for each of the four production projects. Update the constitution to version 1.1.0 and use this convention consistently in the solution, project references, architecture tests, documentation, and SPEC-001 artifacts.

## Alternatives Considered

- Keep `LL.Pace.*` and revise SPEC-001 project requirements. Rejected because the project owner explicitly approved the requested `Pace.*` structure.
- Allow both prefixes. Rejected because two conventions would add ambiguity without providing a demonstrated benefit.

## Consequences

- All four production project names and their project references must use `Pace.*`.
- Architecture tests and documentation must enforce and describe the selected names.
- No architectural dependency rule or layer responsibility changes as a result of this naming decision.
- Existing or future artifacts that state `LL.Pace.*` as the active convention must be updated.
