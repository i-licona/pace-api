# SPEC-002 sequences

## Unexpected exception

```mermaid
sequenceDiagram
    participant C as Client
    participant M as Exception middleware
    participant E as Endpoint / use case
    participant G as GlobalExceptionHandler
    participant R as ApiProblemResponder
    participant P as IProblemDetailsService / writer
    C->>M: Request
    M->>E: Invoke
    E-->>M: Exception
    M->>G: TryHandleAsync
    G->>G: Map and log safe correlation once
    G->>R: Descriptor and status
    R->>R: Check not started / body allowed / unowned
    R->>P: TryWriteAsync once
    P-->>C: 500 problem+json + traceId/errorCode
    G-->>M: Handled true
```

## Authentication / authorization rejection without exception

```mermaid
sequenceDiagram
    participant C as Client
    participant S as Status pages
    participant A as Authorization result handler
    participant B as Default result / Bearer handler
    participant R as Central responder / service
    C->>S: Protected request
    S->>A: Continue pipeline
    A->>B: Default ChallengeAsync / ForbidAsync
    B->>B: Classify safely; set status and challenge headers
    B-->>A: No body
    A->>R: Normalize 401 / 403
    R-->>C: One problem document; preserve headers
    A-->>S: Return
    S->>S: Body exists: do not write again
```

## Validation and atomic identity registration

```mermaid
sequenceDiagram
    participant C as Flutter
    participant API as Authenticated endpoint
    participant H as RegisterIdentity handler
    participant V as FluentValidation
    participant DB as EF identity store / PostgreSQL
    C->>API: POST registration (access token, displayName)
    API->>H: Command plus trusted current actor
    H->>V: ValidateAsync
    alt Invalid input
        V-->>H: Field failures
        H-->>API: Validation Result
        API-->>C: Centralized 400 Problem Details
    else Valid
        H->>DB: RegisterOrGet(issuer, subject)
        DB->>DB: Existing lookup or atomic user+link transaction
        alt Concurrent unique constraint
            DB->>DB: Rollback failed transaction, clean context, reread winner
        end
        DB-->>H: Existing or created User / typed failure
        H-->>API: Result
        API-->>C: 200 identity or centralized problem
    end
```

## Flutter external sign-in

```mermaid
sequenceDiagram
    participant F as Flutter native app
    participant B as System browser
    participant O as OIDC provider
    participant P as PACE API
    F->>F: Random verifier, S256 challenge, state, nonce
    F->>B: Authorization code request
    B->>O: Authenticate user and consent
    O-->>F: Registered redirect: code + state
    F->>F: Verify state
    F->>O: Code + verifier (no client secret)
    O-->>F: Access / ID / optional refresh tokens
    F->>F: SDK validates OIDC response, nonce and ID token
    F->>P: Bearer access token; register / read identity
    P->>P: Validate JWT trust and scopes; authorize local identity
    P-->>F: Identity contract or safe Problem Details
```

## Routing and limiter statuses

```mermaid
sequenceDiagram
    participant C as Client
    participant S as Status pages
    participant R as Routing / limiter
    participant P as Central responder
    C->>S: Request
    S->>R: Continue
    alt Rate limit exceeded
        R->>P: OnRejected + optional Retry-After
        P-->>C: 429 problem
    else Unknown route / method
        R-->>S: Bodyless 404 / 405 + Allow
        S->>P: Normalize original status
        P-->>C: Problem; preserve headers
    end
    S->>S: Skip if already owned / written
```


## Readiness: approved healthy/error contract split

```mermaid
sequenceDiagram
    participant C as Anonymous probe
    participant E as HealthEndpoints
    participant D as IDatabaseReadinessProbe
    participant P as Central responder / IProblemDetailsService
    C->>E: GET /health/ready
    E->>D: CanConnectAsync
    alt Database available
        D-->>E: true
        E-->>C: 200 application/json, status Healthy
    else Database unavailable
        D-->>E: false
        E->>P: service_unavailable / 503
        P-->>C: One problem+json, traceId and errorCode
    end
```

The endpoint selects the error responder before writing a health error body. Status pages do not rewrite a prior unhealthy JSON response. Existing readiness probe behavior is reused; no provider network request is added to this check.
