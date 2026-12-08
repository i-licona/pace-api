# Quickstart: PACE Backend Foundation

**Date**: 2026-11-04  
**Purpose**: Validate the planned foundation end to end. These commands become runnable as the implementation lands.

## Prerequisites

- .NET 10 SDK.
- Docker Desktop with Compose and amd64 image emulation enabled on Apple Silicon.
- `curl` and a shell that can export environment variables.

## Configure a Local Database

```sh
cp .env.example .env
```

Edit `.env` and replace the password placeholder with a local-only value. Do not commit `.env`. The example file contains variable names and placeholders, not usable credentials.

Load the local values into the current shell for the commands below:

```sh
set -a
. ./.env
set +a
```

Start PostgreSQL/PostGIS for host-based API development:

```sh
docker compose up -d --wait db
```

Confirm the PostGIS extension is available:

```sh
docker compose exec db psql -U "$PACE_DB_USER" -d "$PACE_DB_NAME" -c 'SELECT PostGIS_Full_Version();'
```

The named volume mounts at `/var/lib/postgresql`, which is the PostgreSQL 18 image data path. `docker compose down` preserves the volume. Do not add `-v` unless intentionally deleting local database data.

## Run the API from the Host

Export the local environment values and provide the host-side connection string:

```sh
export ConnectionStrings__Pace="Host=localhost;Port=${PACE_DB_PORT};Database=${PACE_DB_NAME};Username=${PACE_DB_USER};Password=${PACE_DB_PASSWORD}"
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://localhost:8080
```

Restore, restore the local EF tool, then run the API:

```sh
dotnet restore Pace.sln
dotnet tool restore
dotnet run --no-launch-profile --project src/Pace.Api
```

In another terminal, confirm the contracts:

```sh
curl -i http://localhost:8080/health/live
curl -i http://localhost:8080/health/ready
curl -i http://localhost:8080/api/v1/system/info
curl -i http://localhost:8080/openapi/v1.json
curl -i http://localhost:8080/not-a-route
```

Expected results:

- Liveness returns HTTP 200 without querying PostgreSQL.
- Readiness returns HTTP 200 while PostgreSQL is available and HTTP 503 after it becomes unavailable.
- System info returns `{"application":"PACE","version":"1.0.0","status":"Running"}`.
- OpenAPI JSON is available in Development only.
- An unknown route returns HTTP 404 with `Content-Type: application/problem+json` and no internal details.

## Run the Complete Compose Stack

```sh
docker compose up --build --wait
```

The API is available at `http://localhost:8080`; repeat the endpoint checks above. The API waits for the database health check and does not apply migrations during startup. To run the API on the host instead, stop only the Compose API service and follow the host instructions while retaining the database service and volume.

Verify the named volume survives a database container restart without leaving test data behind:

```sh
docker compose exec -T db psql -U "$PACE_DB_USER" -d "$PACE_DB_NAME" -c 'CREATE DATABASE compose_volume_probe;'
docker compose restart db
docker compose up -d --wait db
docker compose exec -T db psql -U "$PACE_DB_USER" -d "$PACE_DB_NAME" -c "SELECT datname FROM pg_database WHERE datname = 'compose_volume_probe';"
docker compose exec -T db psql -U "$PACE_DB_USER" -d "$PACE_DB_NAME" -c 'DROP DATABASE compose_volume_probe;'
```

The query must return `compose_volume_probe` after the restart. The final command removes only the temporary verification database.

## Migrations

With the database running and `ConnectionStrings__Pace` set to the host connection string, inspect the baseline and pending model changes:

```sh
dotnet ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

When a future approved schema change introduces a persistent aggregate, create and review a migration, apply it explicitly, and generate an idempotent deployment script:

```sh
dotnet ef migrations add AddApprovedSchemaChange --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output-dir Persistence/Migrations
dotnet ef database update --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

The foundation's initial baseline enables PostGIS but creates no business tables. Use Infrastructure as the EF design-time startup project. Never run schema updates automatically from production API startup.

## Run Tests and Architecture Checks

Docker must be running for integration tests. Run all suites in Debug:

```sh
dotnet test --solution Pace.sln --configuration Debug
```

The integration suite must verify the live API, database connectivity, `PostGIS_Full_Version()`, readiness behavior, system info, and Problem Details. The architecture suite must check the project-reference matrix and forbidden type dependencies. The unit suite runs without Docker/PostgreSQL.

## Stop Services

```sh
docker compose down
```

This stops containers and preserves the named PostgreSQL volume. Removing the volume is destructive and is not part of routine startup/shutdown validation.
