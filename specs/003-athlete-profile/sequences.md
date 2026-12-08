# SPEC-003 sequences

## Trusted identity resolution and create

```mermaid
sequenceDiagram
    participant C as Client
    participant API as Athlete endpoint
    participant H as CreateAthlete handler
    participant I as Identity resolver / existing store
    participant D as Athlete domain
    participant P as Athlete repository / PostgreSQL
    C->>API: POST profile + user access token
    API->>H: Typed create command
    H->>I: Resolve eligible internal owner
    I-->>H: Active owner Guid or known identity error
    H->>H: Validate and check owner/username availability
    H->>D: CreateProfile with owner and UTC instant
    D-->>H: Valid aggregate
    H->>P: Atomic insert
    alt Named owner or username conflict
        P->>P: Dispose failed context, fresh owner lookup
        P-->>H: Existing owner wins; otherwise named username conflict
        H-->>API: Failure Result
        API-->>C: Shared 409 Problem Details
    else Committed
        P-->>H: Saved profile snapshot
        H-->>API: DTO with internal revision
        API-->>C: 201 JSON + Location + ETag + no-store
    end
```

## Read current private profile

```mermaid
sequenceDiagram
    participant C as Client
    participant H as GetCurrentAthlete
    participant I as Identity resolver
    participant P as Athlete repository
    C->>H: Authenticated current-profile query
    H->>I: Resolve active registered owner
    I-->>H: Guid or identity failure
    H->>P: Find by owner only
    P-->>H: Snapshot or absent
    H-->>C: 200 with ETag or shared 404; no write
```

## Atomic patch and losing concurrent request

```mermaid
sequenceDiagram
    participant A as Device A
    participant B as Device B
    participant H as Update handlers
    participant D as Athlete domain
    participant P as EF repository / PostgreSQL
    A->>H: PATCH fields + original If-Match
    B->>H: PATCH fields + same If-Match
    H->>H: Resolve owner, load, validate fields and revision
    H->>D: Build complete valid candidate
    D-->>H: Changed candidate with one new version
    H->>P: A UPDATE WHERE id and original version
    P-->>A: Committed 200 + new ETag
    H->>P: B UPDATE WHERE id and original version
    P-->>H: Zero rows / DbUpdateConcurrencyException
    H-->>B: Shared 412 athlete_concurrency_conflict
```

## No-op verification

```mermaid
sequenceDiagram
    participant C as Client
    participant H as Update handler
    participant D as Athlete domain
    participant P as Athlete repository
    C->>H: Valid current revision and unchanged normalized fields
    H->>D: Evaluate candidate
    D-->>H: No state change
    H->>P: Verify owner/version in short locked read transaction
    alt Still current
        P-->>C: 200 snapshot, same version/time
    else Superseded before final check
        P-->>C: Shared 412; no UPDATE issued
    end
```

Error arrows are schematic: actual HTTP failure writing always goes through the existing result mapper/responder/IProblemDetailsService. Neither Domain nor repository writes an HTTP response.
