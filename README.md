# PACE Backend

.NET 10 backend foundation for PACE, built with Clean Architecture and PostgreSQL/PostGIS.

## Prerequisites

- .NET 10 SDK.
- Docker Desktop or Docker Engine with Compose. Apple Silicon runs the official amd64 PostGIS image through emulation.

## Run the Full Stack

```sh
cp .env.example .env
```

Replace `PACE_DB_PASSWORD` in `.env` with a local-only value and `PACE_OIDC_AUTHORITY` with your external OIDC issuer (see docs/environment-variables.md), then run:

```sh
docker compose up --build --wait
```

The API listens at `http://localhost:8080`. OpenAPI is available at `http://localhost:8080/openapi/v1.json` in Development only.

## Run the API from the Host

Start the database service:

```sh
docker compose up -d --wait db
```

Load `.env` and configure the host connection:

```sh
set -a
. ./.env
set +a
export ConnectionStrings__Pace="Host=localhost;Port=${PACE_DB_PORT};Database=${PACE_DB_NAME};Username=${PACE_DB_USER};Password=${PACE_DB_PASSWORD}"
export Authentication__Oidc__Authority="${PACE_OIDC_AUTHORITY}"
export Authentication__Oidc__Audience="${PACE_OIDC_AUDIENCE}"
export Authentication__Oidc__AllowedClientIds__0="${PACE_OIDC_CLIENT_ID}"
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://localhost:8080
```

Run without the template launch profile so `ASPNETCORE_URLS` is honored:

```sh
dotnet run --no-launch-profile --project src/Pace.Api
```

## Verify

- `GET /health/live` checks only process liveness.
- `GET /health/ready` checks PostgreSQL connectivity.
- `GET /api/v1/system/info` returns PACE name, version and status.
- `GET /openapi/v1.json` is available only in Development.

Restore, build and run the test suites (Docker is required for integration tests):

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release
dotnet test --solution Pace.sln --configuration Debug
```

## Documentation

- [Architecture overview](docs/architecture.md)
- [Environment variables](docs/environment-variables.md)
- [Database migrations](docs/database-migrations.md)
- [Architecture Decision Records](docs/adr/README.md)
- [Developer quickstart and validation](specs/001-pace-backend-foundation/quickstart.md)
- [Foundation specification](specs/001-pace-backend-foundation/spec.md)
- [Implementation plan](specs/001-pace-backend-foundation/plan.md)

`.env`, real credentials, and production connection strings must not be committed. Production database migrations are applied explicitly as a controlled deployment step; the API does not migrate the database on startup.


## Identity and error contracts

SPEC-002 adds `POST /api/v1/identity/registrations` (displayName) and `GET /api/v1/identity/me`. Both require a provider-issued user access token with the respective pace.identity.register/pace.identity.read scope. Registration returns 200 on creation and retries; GET never creates users. Apply the reviewed additive identity migration explicitly before using identity endpoints.

All API errors, including unhealthy readiness 503, use application/problem+json with traceId and stable errorCode. Healthy health/system payloads remain unchanged. A missing/invalid token yields 401 with Bearer challenge; a valid token lacking scope yields 403. See [SPEC-002 design](specs/002-identity-error-handling/plan.md) and [Flutter/provider requirements](specs/002-identity-error-handling/contracts/oidc-flutter.md).

Optional disposable provider protocol smoke test (Docker and Python 3 required): `python3 scripts/validate-oidc.py`. It starts/stops its own isolated Keycloak container and verifies public-client code flow, S256, claims and JWKS rotation without printing tokens. It is not a native Flutter UI/deep-link test and is separate from deterministic CI JWT tests.

## Private athlete profile (SPEC-003)

After explicit local Identity registration, a trusted active user can create `POST /api/v1/athletes`, read `GET /api/v1/athletes/me` and edit `PATCH /api/v1/athletes/me`. No Identity endpoint scopes are required for these private operations. Apply the additive AddAthleteProfiles migration before using the routes; see [migration instructions](docs/database-migrations.md).

Create JSON requires `username` and `displayName`; optional measurements are centimeters/kilograms and the default unit is Kilometers. Success responses carry an opaque ETag and `Cache-Control: no-store`. PATCH sends that exact value as `If-Match`; omitted fields stay unchanged, measurement null clears, and no-op retains the revision. Missing revision428, stale412, duplicate409 and semantic validation422 use the existing Problem Details contract. No public profile search or profile-by-id route exists.

See [SPEC-003 quickstart and verification](specs/003-athlete-profile/quickstart.md), [API contract](specs/003-athlete-profile/contracts/openapi.yaml) and [configuration](docs/environment-variables.md).

## Running activities (SPEC-004)

Active registered users with an Athlete profile can start `POST /api/v1/activities`, send `/pause`, `/resume`, `/finish` and `/discard` under `/api/v1/activities/{id}`, read private details and list their history. Apply AddRunningActivities explicitly before use; see [migrations](docs/database-migrations.md).

Use stable device activity/operation UUIDs, original explicit-offset timestamps and contiguous sequences starting at1. Exact accepted retries return the original snapshot with Idempotency-Replayed:true. Finish202 stays Processing with frozen timing; **only an InProgress or Paused run blocks another start**. Multiple pending Processing runs can coexist with one active run, without waiting for a future processor. No job, completed GPS metric or Processing-discard workaround is claimed. Pre-finish discard is logical and frees the slot.

See [mobile synchronization](docs/activity-synchronization.md), [private API contract](specs/004-running-activities/contracts/openapi.yaml), [cursor key/rate configuration](docs/environment-variables.md) and [validation evidence](specs/004-running-activities/quickstart.md). Existing JWT/PKCE, Identity and Athlete interfaces are preserved.

## GPS tracking and offline synchronization

SPEC005 adds private atomic GPS batches, bounded sync status, explicit complete manifests and ordered point pages under `/api/v1/activities/{activityId}`. It preserves Activity lifecycle and existing OIDC trust. See [GPS synchronization](docs/tracking-synchronization.md) for Q1/Q2, client retry/page contracts, limits and migration/key requirements.
