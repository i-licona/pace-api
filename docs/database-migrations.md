# Database Migrations

EF Core migrations are owned by `Pace.Infrastructure`. The design-time factory reads `ConnectionStrings__Pace` from the process environment; it does not contain a fallback connection or connect to a database merely to build a migration.

## Prerequisites

- .NET 10 SDK and Docker Desktop/Engine.
- The local PostgreSQL/PostGIS service running when applying migrations.
- A development-only `ConnectionStrings__Pace` value. Never use a production connection for local generation or tests.

Load `.env` values and provide a host-side connection string before invoking the commands below:

```sh
set -a
. ./.env
set +a
export ConnectionStrings__Pace="Host=localhost;Port=${PACE_DB_PORT};Database=${PACE_DB_NAME};Username=${PACE_DB_USER};Password=${PACE_DB_PASSWORD}"
dotnet tool restore
```

The `dotnet-ef` tool version is pinned in `.config/dotnet-tools.json` to EF Core 10.0.14.

## Inspect Migrations

```sh
dotnet tool run dotnet-ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

`InitialBaseline` enables PostGIS; subsequent `AddIdentity` and `AddAthleteProfiles` migrations add the approved aggregates. Future migrations require an approved persisted aggregate and its mapping.

## Create and Apply a Migration

After a feature specification introduces a persisted aggregate and its Infrastructure mapping, create and review a migration:

```sh
dotnet tool run dotnet-ef migrations add AddApprovedSchemaChange --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output-dir Persistence/Migrations
dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

For a local development database only, apply explicitly:

```sh
dotnet tool run dotnet-ef database update --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

Review generated SQL before applying it to any shared environment. Production deployment must apply an approved migration script as a controlled deployment step. The API MUST NOT call `Database.Migrate()` automatically during startup.


## SPEC-002 identity migration

The additive AddIdentity migration creates identity.users and identity.external_identities in the existing database. It preserves the InitialBaseline and PostGIS extension. Issuer/subject pairs use a unique case-sensitive C-collated index; external identity user_id uses a restricted-delete foreign key. No credentials/tokens or seed users are stored.

Use the same Infrastructure project/startup-project commands above to generate/review idempotent SQL. The design-time factory needs only ConnectionStrings__Pace and never API/OIDC startup. Apply through the controlled deployment step before enabling identity operations. Do not run migrations on API startup.

Rollback application binaries first while retaining additive identity tables; dropping the schema deletes identity data and requires a separate explicit operational decision. Binary rollback also restores the pre-SPEC-002 readiness error body, which monitoring clients must account for. Retention/deletion, encrypted transport/storage and backup/recovery policy must be established before production release.

## SPEC-003 athlete migration

`20261130172053_AddAthleteProfiles` adds only `athletes.athletes` after AddIdentity. Review its two unique indexes (identity_id and canonical C-collated username), restricted owner FK, eight named checks and application-managed UUID concurrency token. Measurements use `numeric` without precision/scale typmod: bounds plus `scale(value)<=2` reject82.500 instead of rounding it. InitialBaseline, AddIdentity and PostGIS are preserved.

Generate and review the idempotent script with Infrastructure as both project and startup-project using the commands above. Apply the reviewed additive migration explicitly **before deploying the binary that exposes athlete routes**; API startup does not migrate. Automated migration, constraint and race tests use disposable Testcontainers databases only. Binary rollback retains the athlete schema and data; executing Down drops profiles and requires a separate operational decision. Establish existing retention/deletion, TLS/encryption, backup and restore policies before a production release.

## SPEC-004 running activity migration

`20261201045341_AddRunningActivities` follows AddAthleteProfiles and adds only Activities-owned running_activities, pause_intervals and lifecycle_operations. Review root duration/state/open-pause/UUID/sequence checks, the unique non-terminal athlete predicate, identity+operation primary key, activity+sequence and open/opened-sequence pause indexes, restricted Activities-owned FKs and both history indexes. Existing schemas/data/PostGIS are preserved; no cross-module EF entity/navigation or new extension is added.

Use the same Infrastructure project/startup-project commands to inspect idempotent SQL and pending model changes. Apply approved SQL explicitly before exposing the new binary/routes, and provision durable cursor key/certificate mounts. Automated validation uses disposable Testcontainers databases only; startup never migrates. Binary rollback preserves root/journal/receipt data; deleting them or executing Down is a separate destructive decision. No accepted-operation TTL or cleanup worker exists in SPEC-004. Future retention/deletion policy must preserve permanent activity IDs and duplicate recognition.


## SPEC-004 active-policy revision

`20261203205842_AllowMultipleProcessingActivities` follows `20261201045341_AddRunningActivities`. It replaces only the predicate of legacy `ux_running_activities_nonterminal_athlete` with `status IN ('InProgress','Paused')`; the name remains stable for exact constraint recovery. No table/column, root state, pause, version, receipt or snapshot is rewritten. All four prior migration sources/designers and PostGIS are preserved.

Generate/review idempotent SQL and model drift using Infrastructure as both project/startup-project. Ordinary transactional index drop/create can block writes: use a controlled maintenance/write-drain step across every activity host, apply approved SQL explicitly, verify the index/data, deploy the complete revised binary fleet, then resume writes. Startup never migrates. Old hosts still use the old availability precheck; mixed versions or a revised binary against the old broad index do not implement the new product policy. No zero-downtime claim is made. Existing key/certificate mounts and OIDC configuration are unchanged.

Prefer roll-forward recovery. Down restores the old predicate including Processing, so it cannot succeed if an athlete has multiple Processing rows or Processing plus an active row. Under drained writes, inspect old-predicate groups with count>1 before attempting reversal; the stricter unique-index build remains the final integrity check. An incompatible reversal fails and its transaction retains the revised index/migration-history row and all data. Never delete, discard or complete accepted activities merely to force rollback. Binary rollback alone is distinct from reverting the schema/product policy.

Automated upgrade/compatible-reversal/incompatible-reversal tests run only in separate disposable databases; none is authorization to downgrade shared or production infrastructure. Release retention/TLS/encryption and backup/restore requirements remain unchanged.

## GPS tracking migration

`AddGpsTracking` follows `20261203205842_AllowMultipleProcessingActivities`. It adds only tracking.track_uploads, track_batches, track_points, track_batch_points and track_missing_ranges, with internal restricted FKs/checks/PKs and standard FK B-tree support. Geometry is Point4326, longitude X/latitude Y; existing PostGIS and prior schemas/indexes/migrations are preserved.

Generate/review idempotent SQL with the existing Infrastructure design-time factory; use a configured disposable/local design connection and never print secrets:

```sh
dotnet tool run dotnet-ef migrations script 20261203205842_AllowMultipleProcessingActivities --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output /tmp/pace-gps-upgrade.sql
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

Apply approved SQL explicitly before serving Tracking writes; startup never migrates. Binary rollback leaves accepted GPS and receipts intact. Down deletes sensitive accepted history and is a separate destructive release decision, never an automatic rollback path. See [GPS synchronization](tracking-synchronization.md) and the real upgrade/constraint tests in Pace.IntegrationTests.
