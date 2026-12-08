# SPEC-005 sequence diagrams

**Date**: 2026-12-03. Design only; no runtime verification. One physical transaction/context binds Activities-owned access and Tracking writes. Plain Application callbacks make business decisions; infrastructure owns SQL/commit/recovery.

## New batch, identical overlap and atomic acknowledgement

```mermaid
sequenceDiagram
    participant C as Flutter
    participant H as Upload handler / Domain
    participant E as Tracking write executor
    participant A as Public Activities access adapter
    participant R as Tracking repository
    participant DB as PostgreSQL
    C->>H: Stable batch ID and <=100 sequence-keyed points
    H->>H: Fresh current Identity/Athlete, shape-bound plain command
    H->>E: Execute owned tracking operation with plain callback
    E->>DB: Begin READ COMMITTED; bind same scoped context
    E->>A: LockOwnedForTrackingAsync(activity,athlete)
    A->>DB: Owned Activity SELECT FOR SHARE using bound context
    DB-->>A: Current bounds and eligibility
    A-->>E: Plain ActivityTrackingSnapshot or404
    E->>H: Execute callback(snapshot)
    H->>H: Validate basic semantic fields and build canonical Domain request
    H->>R: Insert provisional upload ON CONFLICT DO NOTHING; lock FOR UPDATE
    R->>DB: Same transaction; wait for any preceding writer
    H->>R: Find accepted activity+batch receipt and <=100 memberships
    R-->>H: Absent
    H->>R: Load <=100 existing tuples, bounded neighbors/touched gaps
    R-->>H: Immutable known points and bounded current state
    H->>H: Domain validates new points and computes full change set
    Note over H,R: Q1 identical points recognized, only new points inserted
    H->>R: Stage batch, all memberships, new points, gaps, count/highest/version
    H-->>E: Plain successful outcome, not yet sent to client
    E->>DB: SaveChanges and commit
    E-->>H: Committed immutable acknowledgement
    H-->>C:200 acceptedPointCount=recognized entries, replay=false
```

A validation/state error returns a plain failure to the executor, which rolls back the provisional root/any staged work. No acknowledgement or accepted key exists. Foreign Activity is rejected before exposing Tracking metadata.

## Exact historical replay after later state changes

```mermaid
sequenceDiagram
    participant C as Client / fresh host
    participant H as Handler
    participant E as Executor and Activities guard
    participant R as Tracking store
    C->>H: Same activity+batch ID or completion ID and semantic content
    H->>E: Fresh eligible athlete, owned Activity lock
    E->>H: Authorized snapshot even if new-write eligibility is now false
    H->>R: Lock upload; read immutable accepted receipt
    R-->>H: Original tuple/memberships/count or manifest/summary
    H->>H: Exact typed comparison, no new-state/time/soft-limit decision
    H-->>E: Historical outcome with IsReplay
    Note over E,R: No raw point/root/counter/reception/Version change
    E-->>C:200 original acknowledgement, Idempotency-Replayed=true
```

Batch alreadyProcessed is true only here. A new batch ID after Completed conflicts even when point content is identical. Current identity/ownership never bypasses authorization. Changed content cannot reuse an accepted identity.

## Ingestion versus Activity terminal transition

```mermaid
sequenceDiagram
    participant T as Tracking write
    participant A as Existing Activity mutation
    participant DB as Same PostgreSQL
    T->>DB: Activity FOR SHARE in Tracking transaction
    DB-->>T: Owned eligible InProgress/Paused/Processing
    A->>DB: Conditional Activity status UPDATE
    Note over A,DB: Status update waits for conflicting shared row lock
    T->>DB: Lock upload, validate bounded batch, save all effects
    T->>DB: Commit; release Activity lock
    DB-->>T:200 accepted while eligible at commit
    DB-->>A: UPDATE may proceed and commit after Tracking
```

If Discard/Completed status commits first, the guard sees the terminal state and rejects a genuinely new write. Tracking never updates Activity Version/lifecycle to obtain this guarantee. FOR KEY SHARE and a separate-connection lock lease are insufficient designs for this requirement.

## Completion versus a different incoming batch

```mermaid
sequenceDiagram
    participant F as Completion handler / host A
    participant B as Batch handler / host B
    participant DB as PostgreSQL
    F->>DB: Owned Processing Activity FOR SHARE; upload FOR UPDATE
    B->>DB: Same Activity FOR SHARE; request upload FOR UPDATE
    Note over B,DB: Batch waits on upload lock, not a process-local lock
    F->>DB: Verify count=highest=N, no gaps, valid manifest; freeze bounds
    F->>DB: Commit Completed + original summary
    DB-->>F:200 Completed Tracking only
    DB-->>B: Acquire upload lock; see committed Completed
    B->>DB: Lookup original batch receipt
    alt Previously accepted exact batch
        DB-->>B: Immutable original receipt
        B-->>B: Replay200 without insertion
    else Genuinely new batch ID
        B-->>B:409 track_upload_already_completed; rollback
    end
```

If the batch holds the upload lock first, it commits before completion verifies its exact set. A manifest that omits/adds points conflicts instead of finalizing an unstable dataset. First-upload creation uses transactional upsert then a fresh locked read under the same order.

## Q2 points accepted before final interval exists

```mermaid
sequenceDiagram
    participant C as Owner
    participant A as Activities
    participant T as Tracking
    C->>A: Existing run InProgress from12:00
    C->>T: Batch sequence1@12:00,2@12:15,3@12:30
    T-->>C:200 durable3-point acknowledgement; final interval unknown
    C->>A: Later synced Finish occurrence12:20
    A-->>C:202 Processing, lifecycle timing frozen
    C->>T: Read points
    T-->>C: Bounded page; seq3 OutsideFinalInterval, declared reference
    Note over T: No raw point/reception/old acknowledgement update
    C->>T: Complete original manifest expected3,last3
    T->>T: Full count/sequence proof; include old classified point
    T-->>C:200 Completed upload,3 points, final bounds frozen
    Note over A,T: Activity stays Processing; no GPS metric or job fabricated
```

All example instants must be in the past or under a controlled test clock. A genuinely new sample outside known finish+5s would still be rejected. WithinFinalInterval is not movement validation.

## Read-only progress and bounded gap repair

```mermaid
sequenceDiagram
    participant C as Owner
    participant E as Read executor
    participant A as Activities public reader
    participant R as Tracking reader
    C->>E: Status or limit/cursor point page
    E->>E: Begin read-only REPEATABLE READ, bind context
    E->>A: Nonlocking owned Activity snapshot
    A-->>E: Owner/bounds or404
    E->>R: Root + first101 gaps or <=501 sequence points
    R-->>E: One snapshot, no provisional insert
    E-->>C: Bounded status/page and classification reference
    C->>C: Repair returned gaps; refresh for later truncated gaps
```

Missing upload is a logical empty Receiving view, not a completed route or write. Receiving can gain earlier sequences between requests; Completed uses frozen bounds/data for stable traversal. A valid owner/activity cursor continues across hosts using the durable shared ring and its distinct Tracking purpose.
