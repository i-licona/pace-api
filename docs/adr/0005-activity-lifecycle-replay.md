# ADR-0005: Activity lifecycle, durable replay and single active ownership

**Status**: Proposed
**Date**: 2026-11-30
**Design revised**: 2026-12-03
**Implementation reviewed**: 2026-12-03 — revised policy verified with316/316 final solution cases and Release0warnings/0errors; evidence in quickstart.md
**Decision owner**: PACE maintainers

## Context

SPEC-004 adds mobile offline-compatible runs to the existing backend. The revised SPEC-004 input of2026-12-03 supersedes the earlier Processing-blocking clarification: at most one InProgress or Paused run per athlete occupies the active slot. Processing, Completed and Discarded do not block a new run. Multiple pending Processing rows may coexist with one active run. Operations must preserve original occurrence times, remain safely retryable after lost responses/restart and reject competing histories without overwrites. Existing Identity/Athlete behavior and central error writing remain intact.

## Decision

Use an Athletes-owned public application resolver for trusted IdentityId/AthleteId. Activities owns its root, pause intervals and immutable accepted-operation journal in the existing context, querying no foreign module sets. PostgreSQL partial unique athlete index enforces one InProgress/Paused run; operation identity is unique per local identity and sequence per activity.

Domain produces a validated candidate and bounded pause effects. Load current pause state from one root snapshot; do not assemble root/open-child across separate READ COMMITTED queries. EF compares original Guid Version while one transaction saves root, pause effects and the accepted outcome. After named uniqueness/concurrency failure, dispose the failed context and recover the scoped immutable receipt first; otherwise classify exact known conflicts. Include named pause uniqueness races; unknown constraints remain unexpected. Never reload/reapply automatically or claim rollback after an uncertain commit acknowledgment.

Compare typed semantic tuples, normalizing UTC/microsecond-representable accepted instants without rounding finer input. Keep original occurrence/reception distinct, accumulate fractional pause time before flooring totals and retain accepted facts/outcomes without expiry. A replay is a historical result, explicitly marked; it is not the current activity representation. Current sequence plus internal Version support concurrency without imposing online If-Match fetching on the offline chain.

Use owner/filter-bound protected keyset cursors with durable shared Data Protection keys and explicit production key protection configuration, including active encryption and configured prior decryption certificates for rotation. Keep all HTTP/JSON/protection types in Api/Infrastructure as appropriate; no new production package/project, distributed broker, cleanup worker or GPS processor.

## Alternatives considered

Process locks do not protect multiple hosts. Raw JSON/hash-only comparison misclassifies semantic equality or relies unnecessarily on hashing. Expiring accepted deduplication permits duplicate lifecycle changes. Independent state/outcome saves break retry recovery. Last-write-wins, blind mutation retries and always-Completed finish responses contradict the specification. Strong ETags based only on root Version misrepresent live timing snapshots. Offset/plain cursors fail stability/tamper requirements; ephemeral keys fail restart behavior.

## Consequences

Finishing releases the active slot and leaves the finished run Processing with frozen timing. Processing is not silently completed/discarded and still rejects new mobile mutations. Multiple pending runs are valid; future processing is outside this revision. Accepted journal/outcomes grow with retained lifecycle history, while mutation reads stay bounded. Deployments must provision shared durable protected cursor keys/certificates and apply an additive migration before rollout. Roll-forward recovery is preferred: the old broader index cannot be recreated over multiple Processing or Processing-plus-active histories. A failed transactional Down must leave revised index/data/history intact; never delete or fabricate state changes to force rollback. Binary rollback alone does not restore a compliant product policy. Actual privacy, transaction/race, restart and cursor-key tests are mandatory; correctness tests do not establish a capacity SLA. No job/worker or external domain-event publication is claimed.

## Revision implementation design

The internal query was renamed from HasNonTerminalAsync to HasActiveAsync and narrowed to InProgress/Paused. Preserve existing Domain transitions, scoped accepted outcomes, HTTP contracts and original-Version writes. Keep the physical ux_running_activities_nonterminal_athlete as a documented legacy name to preserve exact constraint recovery. Migration20261203205842_AllowMultipleProcessingActivities follows the existing Activity migration and transactionally replaces only its predicate with the same two-state definition. Never edit historical migrations or rewrite roots/receipts. Ordinary index DDL requires a controlled write-drained rollout; do not claim zero downtime or serve mixed old/new behavior as compliant.

The predicate and migration choices are supported by [PostgreSQL18 partial indexes](https://www.postgresql.org/docs/18/indexes-partial.html) and [transactional index creation](https://www.postgresql.org/docs/18/sql-createindex.html). Revised tests must include Finish-commit uncertainty followed by a different start and old frozen replay, concurrent starts with Processing history, upgrade preservation and conditional non-destructive reversal. No cross-run chronology or Processing-count limit is added.

## Review and affected specifications

The previous implementation review on2026-11-30 and295-pass evidence concern the former policy; they are preserved in [history](../../specs/004-running-activities/history/2026-11-30/quickstart.md). Revised design reviewed2026-12-03 against [SPEC-004](../../specs/004-running-activities/spec.md) and [plan](../../specs/004-running-activities/plan.md), preserving SPEC001–003. Revised implementation review2026-12-03 verified the104-case Activity suite, real two-host races, actual before/after-Finish commit recovery, preserved upgrade facts, compatible reversal and transactional incompatible reversal refusal. Final full-solution results are recorded in quickstart.md; no production migration/deployment occurred. This ADR remains **Proposed**; no maintainer acceptance is fabricated. ADR0002/0003/0004 statuses remain unchanged. Release retention/deletion, TLS/encryption and backup/restore policies remain operational prerequisites; no deployment is claimed.
