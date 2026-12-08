# SPEC-002 database and application model

## Ownership

Identity owns `identity.users` and `identity.external_identities` in the existing PostgreSQL database and PaceDbContext. EF Fluent API configurations live in Infrastructure; Domain has no ORM annotations. Existing PostGIS baseline migration remains unchanged. No athlete, activity, tracking or statistics table is added.

## User aggregate

| Column | Type | Constraint / behavior |
| --- | --- | --- |
| id | uuid | Primary key; server-generated UUID; immutable |
| display_name | varchar(100) | Required; trim outer whitespace; normalized length 1–100 Unicode scalar values; reject control characters |
| is_active | boolean | Required; defaults true; disabled account cannot register again or read protected identity |
| created_at_utc | timestamptz | Required; application UTC creation timestamp; immutable |

Domain User enforces display name and activation invariants. No public enable/disable endpoint is introduced. Initial disabled fixtures are inserted through test infrastructure; administrative lifecycle is deferred.

## External identity

| Column | Type | Constraint / behavior |
| --- | --- | --- |
| id | uuid | Primary key; server-generated UUID; immutable |
| user_id | uuid | Required FK to identity.users(id); delete restricted |
| issuer | varchar(512) | Required; exact validated token issuer; length 1–512; case-sensitive ordinal identity |
| subject | varchar(255) | Required; exact opaque validated subject; length 1–255; case-sensitive ordinal identity |
| linked_at_utc | timestamptz | Required; application UTC creation timestamp; immutable |

Unique constraint `ux_external_identities_issuer_subject` on (issuer, subject), with PostgreSQL case-sensitive deterministic equality (C collation) rather than locale/case-insensitive identity matching. Index user_id. One User may own multiple ExternalIdentity rows conceptually; SPEC-002 creates exactly one link and exposes no linking operation. Never normalize case, remove issuer slashes or substitute email; accepted issuer must already match trusted OIDC configuration. Provider issuer longer than 512 or subject longer than 255 is rejected as authentication_required before persistence.

Use database checks for stored length/nonblank display name; Unicode-scalar/control validation stays in Domain/Application. FluentValidation must use scalar counting consistent with PostgreSQL char_length rather than default UTF-16 Length semantics. Nullable is disabled for every listed field. No email, password hash, access/refresh token, provider secret or raw claims stored.

## Registration transaction and concurrency

POST registration calls IIdentityStore.RegisterOrGet using trusted issuer+subject and a validated display name. Query existing link first; if present, return existing active user (200); do not update display_name. Otherwise create User and ExternalIdentity in one EF transaction. On only the named unique-constraint violation, roll back the entire failed transaction, discard failed tracked entities, then reread the winning identity using a clean context/transaction. Return the winner; do not retry inserts indefinitely. Bound recovery to one reread after the winning transaction becomes visible; if a transient visibility/connection failure prevents recovery return service_unavailable so the client may retry. No orphan User row survives rollback. Do not share one DbContext across parallel requests.

Translate Npgsql transient connectivity failures to Unavailable only at the identity persistence port. Translate DbUpdateConcurrencyException to Conflict if a future actual update triggers it. Unrelated SQLSTATE 23505 constraints or arbitrary DB faults remain internal_error. Fresh-read query never creates a user. Race tests require twenty simultaneous HTTP registration requests, same association, exactly one user and link; distinct issuers with the same subject stay distinct in lower-level identity tests (only one issuer is trusted by a running API).

## Application-only records

- Result<T>: exactly one success value or ApplicationError; invalid combination prohibited.
- ApplicationError: ErrorKind enum (Validation, NotFound, Conflict, Forbidden, RuleViolation, Unavailable, Unexpected), stable code and optional safe validation failures. No HTTP integers/framework types.
- ValidationFailure: field, rule code and safe message; never attempted value.
- ICurrentActor: validated issuer/subject and permissions; Api implementation reads trusted ClaimsPrincipal, never raw request body identity fields.
- IIdentityStore: concrete registration-and-read persistence port; no IQueryable, EF entities or generic CRUD exposure.

## Migration and lifecycle

Add one versioned migration after InitialBaseline to create identity schema, tables, FK/indexes/checks. No seed users or credentials. Test migration from a fresh DB and from SPEC-001 baseline; assert PostGIS remains available. Review generated SQL and apply through the existing documented explicit deployment procedure. API startup never migrates. Reverting app binaries may leave the additive tables; dropping tables deletes identity data and is not part of automatic rollback. Persist only required identity data; production retention/deletion policy remains a release prerequisite from the constitution, not a new implementation endpoint.


## State and ownership details

User creation transitions absent → active. A provisioned inactive user remains inactive on registration retry; no implicit reactivation exists. There are no public deactivate/reactivate/link/delete operations in this slice. Association ownership is immutable; identity registration never updates the winner's display name. In concurrent requests with different valid names, the committed winner's name is returned by all successful calls.

For registration use an explicit PostgreSQL READ COMMITTED transaction and one operation-local context, one SaveChangesAsync and explicit commit. Do not enable implicit retry execution strategies for this transaction. A transaction makes the user and association visible atomically. The named unique conflict is resolved after rollback with a separate context/read; do not reuse the failed transaction's tracking state. If the winner unexpectedly cannot be read, return typed Unavailable rather than success, reinsertion or indefinite retry. No data repair/admin workflow is implied.

Output is an Application IdentityDto projection (id, displayName, createdAtUtc), not a Domain entity or EF proxy. API maps it explicitly into IdentityResponse. All timestamps in the projection use UTC. Cancellation flows from HTTP through handler/store to EF; a disconnected caller may still have committed a transaction, so retries resolve by issuer+subject rather than assuming cancellation guarantees rollback.


## Identity relationship diagram

```mermaid
erDiagram
    USER ||--o{ EXTERNAL_IDENTITY : owns
    USER {
        uuid id PK
        varchar display_name
        boolean is_active
        timestamptz created_at_utc
    }
    EXTERNAL_IDENTITY {
        uuid id PK
        uuid user_id FK
        varchar issuer "unique with subject"
        varchar subject "opaque case-sensitive"
        timestamptz linked_at_utc
    }
```

The diagram expresses the storage relationship only; SPEC-002 exposes neither multi-provider linking nor account lifecycle administration.
