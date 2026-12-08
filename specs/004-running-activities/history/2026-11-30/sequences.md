# SPEC-004 sequence diagrams

These describe the planned implementation. All error writing remains in the existing shared API mapper/responder/service.

## Admission, new start and atomic receipt

```mermaid
sequenceDiagram
    participant C as Flutter
    participant API as Activity API
    participant H as Start handler
    participant A as Athletes resolver
    participant I as Existing Identity resolver
    participant P as Activities repository
    participant DB as PostgreSQL
    C->>API: Start UUID, operation UUID, sequence1, occurrence
    API->>H: Strict typed command
    H->>A: Resolve current eligible athlete
    A->>I: Resolve active local identity
    I-->>A: IdentityId or established error
    A-->>H: IdentityId + AthleteId or missing profile
    H->>P: Read scoped accepted operation
    P-->>H: Absent
    H->>H: Validate time, UUID availability and single slot
    H->>H: Domain Start + frozen outcome
    H->>P: Save root + accepted operation/outcome
    P->>DB: Begin READ COMMITTED
    P->>DB: One SaveChanges, unique indexes arbitrate
    P->>DB: Commit
    P-->>H: New accepted outcome
    H-->>API: Plain outcome
    API-->>C: 201, Location, replay=false, no-store
```

## Exact old operation replay after later transitions

```mermaid
sequenceDiagram
    participant C as Flutter
    participant H as Lifecycle handler
    participant A as Current athlete resolver
    participant P as Activities repository
    C->>H: Repeat same operation UUID and semantic content
    H->>A: Fresh eligibility
    A-->>H: Trusted identity + athlete
    H->>P: Owner-scoped activity lookup (identifier route)
    P-->>H: Current owned activity
    H->>P: Find accepted identity + operation
    P-->>H: Original tuple and frozen snapshot
    H->>H: Exact semantic comparison
    Note over H,P: No new sequence/state/future-time check or mutation
    H-->>C: Original snapshot, replay=true
    Note over C: Historical response is not current state; reconcile with GET
```

## Two devices compete for one next sequence

```mermaid
sequenceDiagram
    participant A as Device A
    participant B as Device B
    participant H as Independent handlers/hosts
    participant P as Repository/PostgreSQL
    A->>H: New operation A, next sequence
    B->>H: New operation B, same next sequence
    H->>P: Detached owner read and operation lookup
    P-->>H: Same original version, no receipts
    H->>P: A conditional root + interval + receipt save
    P-->>A: Commit accepted result
    H->>P: B conditional root + interval + receipt save
    P-->>H: Version zero rows or sequence23505
    H->>P: Dispose failed context; fresh operation B lookup
    P-->>H: No accepted operation B
    H-->>B: 409 activity_concurrency_conflict, no partial writes
```

For two copies of operation A instead, fresh lookup recovers A's equal tuple and returns replay. A changed tuple under the same scoped operation UUID returns idempotency_conflict. No loser is automatically re-executed against the new state.

## Finish while paused and pending processing

```mermaid
sequenceDiagram
    participant C as Flutter
    participant H as Finish handler/Domain
    participant P as Activities repository
    C->>H: Finish next sequence and original occurrence
    H->>H: Eligible owner, no receipt, valid sequence/state/time
    H->>H: Close open pause at finish, calculate integer totals
    H->>H: Processing candidate + original finish snapshot
    H->>P: Commit root + interval closure + receipt together
    P-->>H: Committed
    H-->>C: 202 Processing, processingPending=true, Location
    Note over H,P: No job, worker or Completed transition is fabricated
    C->>H: Start another run
    H-->>C: 409 active_activity_exists while Processing persists
```

## History continuation across instances

```mermaid
sequenceDiagram
    participant C as Client
    participant H as History handler
    participant K as API protected cursor adapter
    participant P as Activities history reader
    C->>H: Limit, filters, optional opaque cursor
    H->>H: Resolve eligible owner; validate query
    H->>K: Decode with trusted owner + normalized filters
    K-->>H: Plain keyset position or safe validation failure
    H->>P: Owner/filter query, tuple position, limit+1
    P-->>H: Ordered root summaries
    H->>H: Calculate read-only snapshots at declared observation
    H->>K: Encode last returned row if more remain
    K-->>H: Protected continuation via durable shared keys
    H-->>C: Items, nextCursor, hasMore; no-store
```
