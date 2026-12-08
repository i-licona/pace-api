# SPEC-003 domain and persistence model

## Aggregate and ownership

Athlete is a concrete aggregate root with private setters and explicit creation/update behavior. IdentityId is an immutable Guid referring to the active local user resolved through Identity's application contract. Athlete Domain never references User, JWT, HttpContext, EF or ProblemDetails. The existing User/ExternalIdentity model and identity schema are not changed.

Username and DisplayName are immutable value objects with value equality. PhysicalMeasurements may be one immutable pair of nullable decimals; DistanceUnit is a domain enum with Kilometers and Miles only. No speculative AggregateRoot base, event collection or distributed event consumer is added.

## athletes.athletes

| Domain / column | Storage | Required constraints and semantics |
| --- | --- | --- |
| Id / id | uuid | Primary key; server-generated nonempty Guid; immutable; no database generation |
| IdentityId / identity_id | uuid | Required; immutable; unique ux_athletes_identity_id; FK identity.users(id), ON DELETE RESTRICT |
| Username / username | varchar(24), C collation | Required; canonical ASCII lowercase, 3–24 chars; first letter a–z, remaining a–z/0–9/underscore/period; unique ux_athletes_username |
| DisplayName / display_name | varchar(60) | Required; trimmed outer Unicode whitespace; 2–60 Unicode scalar values; no controls; preserve internal spacing and accents; not unique |
| HeightCm / height_cm | numeric (no typmod) | Nullable; if present 80–250 inclusive and decimal scale<=2; reject rather than round |
| WeightKg / weight_kg | numeric (no typmod) | Nullable; if present 20–350 inclusive and decimal scale<=2; reject rather than round |
| PreferredDistanceUnit / preferred_distance_unit | varchar(10) | Required; only Kilometers or Miles; create omission defaults Kilometers, explicit null invalid |
| CreatedAtUtc / created_at_utc | timestamptz | Required; DateTime.Kind.Utc; immutable; supplied by TimeProvider-derived UTC instant |
| UpdatedAtUtc / updated_at_utc | timestamptz | Required; initially creation instant; changes once per committed actual mutation; >= created_at_utc |
| Version / version | uuid | Required/nonempty; initial random Guid; IsConcurrencyToken; ValueGeneratedNever; changes once per committed actual mutation |

Named checks: ck_athletes_username uses ASCII regex `^[a-z][a-z0-9_.]{2,23}$`; ck_athletes_reserved_username rejects admin/administrator/support/pace/system/official/root; ck_athletes_display_name enforces char_length between2and60 and nonblank stored trimmed value; ck_athletes_height and ck_athletes_weight enforce nullable ranges and scale<=2; ck_athletes_distance_unit allows only the two string values; ck_athletes_timestamps checks update>=creation; ck_athletes_nonempty_ids rejects zero UUID ids/owner/version. Mapping uses Fluent API only. Unicode trim/control semantics remain explicitly verified in Domain/Application; do not pretend PostgreSQL btrim matches every .NET Unicode whitespace rule.

Use no fixed precision/scale typmod for measurements: PostgreSQL numeric(5,2) would round before checking. Unconstrained numeric plus bounds and scale checks gives the intended effective maximum precision without coercion. Validate decimal encoded scale before persistence, including rejecting 82.500 (scale3) even though its mathematical value equals82.5. The same direct-database insert must fail its named check. Nonfinite numeric values are excluded by finite range checks. No binary floating-point columns.

Both unique indexes serve point lookups; a separate nonunique identity/username index is redundant. Restricted owner FK is metadata in Infrastructure, not an Athlete navigation to or permission to query Identity's private implementation. No automatic cascade deletes, public delete endpoint or username history table. A username becomes available after a successful rename because uniqueness concerns current profiles only; future reservation/history rules require a later specification.

## Application contracts

| Contract | Fields / behavior |
| --- | --- |
| ICurrentIdentityResolver | ResolveAsync returns Result<Guid> for the eligible local owner; composes existing ICurrentActor/IIdentityStore inside Application.Identity |
| AthleteDto | Public id, username, displayName, nullable heightCm/weightKg, preferredDistanceUnit, UTC createdAtUtc/updatedAtUtc plus internal Version for Api header mapping |
| FieldChange<T> | IsSpecified and optional Value; no JSON attributes/types; missing differs from explicit null |
| RevisionCondition | Missing, Invalid, NonMatching or Exact with parsed expected Guid; no HTTP types/header names. Api performs canonical opaque comparison; handler tests current aggregate version before store |
| IAthleteRepository | Owner-scoped detached lookup, username availability excluding current id, create and conditional save/no-op verification; no generic CRUD/IQueryable |
| ApplicationError | Existing transport-free result; append only required precondition categories/codes; no HTTP integer or ProblemDetails |

For an opaque strong tag whose canonical revision cannot be decoded, Api sets NonMatching rather than Invalid if the entity-tag syntax is valid. For a canonical token it supplies its Guid, but must also require exact lowercase canonical text; do not accept alternative Guid spellings. The Application handler compares that expected Guid with the loaded profile version. The repository repeats the decisive comparison at persistence.

## State transitions and concurrency

- Absent profile → Created after a successful atomic insert; original identity ownership never changes.
- Valid changed patch → validate complete candidate → conditional UPDATE by original version → new version/time only after commit. Domain may construct the candidate version/time before save; do not return it or publish it if persistence rejects it.
- Valid no-op → final conditional owner/version read with row lock → unchanged profile/version/time. Read committed transaction contains no UPDATE.
- Invalid, duplicate, missing/stale version or database failure → no partial state change; uniqueness failures rollback the candidate, and failed contexts are disposed.
- A client timeout/cancellation after commit does not imply rollback; reconcile with a new GET and current ETag. Duplicate create is409, never silently another profile; stale patch is412.

Do not reuse a failed EF context, catch all unique violations as username conflicts, or apply original request changes after reloading a newer profile. An unknown named constraint/check failure after application validation is an unexpected fault, not a guessed business error. Known temporary outages use the established transient-failure translation, including its EF wrapper.

## Migration policy

Generate one AddAthleteProfiles migration after 20261122235451_AddIdentity with Pace.Infrastructure as project/startup-project. Preserve all historical migrations, identity tables and PostGIS. Review actual SQL including nullable numeric-scale and unique/FK/check definitions. Verify fresh database and baseline+identity upgrade paths. No athlete seed data, credentials or startup migrations. Rollback binaries while leaving additive data intact; destructive schema rollback is a separately authorized operation.

```mermaid
erDiagram
    IDENTITY_USER ||--o| ATHLETE : owns
    ATHLETE {
        uuid id PK
        uuid identity_id FK,UK
        varchar username UK
        varchar display_name
        numeric height_cm
        numeric weight_kg
        varchar preferred_distance_unit
        timestamptz created_at_utc
        timestamptz updated_at_utc
        uuid version
    }
```

The diagram shows storage association only; Identity supplies eligibility through its public application boundary, not a cross-module domain navigation.
