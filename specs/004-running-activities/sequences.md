# SPEC-004 sequence diagrams

**Revision**: 2026-12-03. These describe the target revised behavior, not executed runtime verification. All error writing remains in the existing shared API mapper/responder/service.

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
    H->>H: Validate time, UUID availability and InProgress/Paused slot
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
    H->>P: Check new UUID and HasActiveAsync (InProgress/Paused only)
    P-->>H: No active activity; Processing ignored for availability
    H->>P: Commit new InProgress root and its own receipt
    P-->>H: Committed; prior Processing root untouched
    H-->>C: 201 new run; old run still processingPending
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


## Multiple Processing records and simultaneous starts

```mermaid
sequenceDiagram
    participant A as Device A / host A
    participant B as Device B / host B
    participant P as Activities repository
    participant DB as PostgreSQL
    Note over P,DB: Same athlete has retained Processing rows and no active row
    A->>P: New Start A, own UUID/key, sequence1
    B->>P: New Start B, different UUID/key, sequence1
    P->>DB: Independent HasActive queries see no InProgress/Paused
    P->>DB: Insert A root and receipt in one transaction
    DB-->>A: Commit201
    P->>DB: Insert B root and receipt
    DB-->>P: Named unique index23505 for active athlete
    P->>P: Dispose failed transaction/context
    P->>DB: Fresh identity+operation B lookup
    DB-->>P: No accepted receipt B
    P-->>B:409 active_activity_exists; no root/receipt B
    Note over P,DB: Prior Processing roots, versions, totals and receipts unchanged
```

## Finish/start observation order and explicit retry

```mermaid
sequenceDiagram
    participant F as Finish client / host A
    participant S as Start client / host B
    participant DB as PostgreSQL
    Note over F,DB: Old run initially InProgress or Paused
    S->>DB: Start preflight HasActive
    DB-->>S: Old active row
    S-->>S:409 active_activity_exists; reserve no IDs
    F->>DB: Atomic root Processing + optional pause close + finish receipt
    DB-->>F: Commit202
    S->>DB: Explicit retry same rejected IDs, fresh HasActive
    DB-->>S: No active row
    S->>DB: Commit new root + start receipt
    DB-->>S:201
    Note over F,S: If initial preflight occurs after Finish commit, first Start may201
```

## Lost Finish acknowledgment followed by another run and old replay

```mermaid
sequenceDiagram
    participant C as Mobile client
    participant A as Host A
    participant DB as PostgreSQL
    participant B as Fresh host B
    C->>A: Finish old run, stable operationId, next sequence
    A->>DB: Root Processing + pause closure + frozen receipt
    DB-->>A: Actual commit
    A-->>C:503 or aborted acknowledgment; outcome uncertain to client
    C->>B: Different new Start UUID/key
    B->>DB: No active row; commit new InProgress root + receipt
    DB-->>B: Committed
    B-->>C:201
    C->>B: Exact old Finish retry
    B->>DB: Re-resolve eligible owner; read old owned root and scoped receipt
    DB-->>B: Original Finish tuple and Processing snapshot
    B-->>C:202 original snapshot, replay=true
    Note over B,DB: New active root/Version/receipt remains unchanged
```

Before-commit Finish failure instead rolls back root/pause/receipt changes: old run stays active and blocks a different start. A retry of the unchanged rejected Start may succeed after Finish actually commits. Neither path silently replays a mutation or fabricates processing completion.
