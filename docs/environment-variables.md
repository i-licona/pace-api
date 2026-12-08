# Environment Variables

Local values belong in `.env`, which is ignored by Docker build context and must not be committed. Start from `.env.example` and replace its password placeholder. Production secrets must come from an approved secret/configuration provider.

## Local PostgreSQL/PostGIS

| Variable | Required | Default | Description |
|---|---|---|---|
| `PACE_DB_NAME` | No | `pace` | Local database name. |
| `PACE_DB_USER` | No | `pace` | Local database user. |
| `PACE_DB_PASSWORD` | Yes | None | Local-only password; Compose fails to interpolate if unset. |
| `PACE_DB_PORT` | No | `5432` | Host port bound to `127.0.0.1`; the container listens on 5432. |

Compose passes the database connection to the API as `ConnectionStrings__Pace` using the internal host name `db`.

## API Process

| Variable | Required | Default | Description |
|---|---|---|---|
| `ConnectionStrings__Pace` | Required for readiness | None | .NET hierarchical configuration key for Npgsql. Compose provides it from the database variables; host execution uses `Host=localhost`. |
| `ASPNETCORE_ENVIRONMENT` | No | `Production` in a published container | Compose sets `Development` for local OpenAPI. Set explicitly for host execution. |
| `ASPNETCORE_HTTP_PORTS` | No | Image sets `8080` | HTTP port inside the API container. |
| `ASPNETCORE_URLS` | No | Host/launch-profile dependent | Optional host URL binding. Use `dotnet run --no-launch-profile` when supplying it to avoid launch settings overriding the value. |

## Optional OpenTelemetry Export

Instrumentation is enabled regardless of whether a collector is configured. To export telemetry, set standard OTLP variables for an OTLP-compatible receiver. Compose does not include a collector.

| Variable | Required | Default | Description |
|---|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | No | SDK default | Collector base endpoint for traces, metrics, and logs when configured. |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | No | `grpc` | OTLP transport; `grpc` or `http/protobuf`. |
| `OTEL_SERVICE_NAME` | No | Host application name | Service name attached to telemetry resources. |
| `OTEL_EXPORTER_OTLP_HEADERS` | No | None | Optional collector headers; treat as secret if they contain credentials. |

Do not put real passwords, access tokens, or collector credentials in `.env.example`, source control, API responses, logs, or telemetry attributes.


## SPEC-002 external identity and rate limits

Configure `Authentication__Oidc__Authority` (exact issuer), `Authentication__Oidc__Audience` (API resource), and `Authentication__Oidc__AllowedClientIds__0` (public native client id). Missing configuration fails startup. The API never uses a client secret or issues tokens. Native clients obtain access tokens through Authorization Code + S256 PKCE at the provider.

Reference profile: `Authentication__Oidc__AccessTokenProfile=KeycloakBearer`, `Authentication__Oidc__ClientIdClaim=azp`, `Authentication__Oidc__AllowedAlgorithms__0=RS256`. This implementation accepts the Keycloak-compatible access-token profile; another provider must issue the equivalent configured claims or add a reviewed profile adapter. Only the configured trusted issuer/audience/client is accepted; arbitrary opaque access tokens and ID tokens are not supported.

`Authentication__Oidc__RequireHttpsMetadata=true` is mandatory in Production; `false` is only for local Development/tests. `Authentication__Oidc__ClockSkewSeconds` is 0–120 (default 60). Scope policy names use `Authentication__Oidc__RegisterScope=pace.identity.register` and `Authentication__Oidc__ReadScope=pace.identity.read`; configure the provider to issue these delegated scopes and audience pace-api. Both settings must be nonempty distinct safe OAuth scope values.

`RateLimiting__RegistrationPermits=60`, `RateLimiting__ReadPermits=120`, `RateLimiting__WindowSeconds=60` are positive per-instance fixed-window limits with no queue. Retry-After is supplied when the limiter provides an estimate. Identity requests partition by validated issuer+subject; anonymous requests use connection IP. No untrusted forwarded-header configuration is enabled. Health routes have no limiter policy. Multiple API instances multiply effective aggregate limits.

Docker Compose maps `PACE_OIDC_AUTHORITY`, `PACE_OIDC_AUDIENCE`, `PACE_OIDC_CLIENT_ID`, `PACE_OIDC_REQUIRE_HTTPS`, `PACE_OIDC_CLOCK_SKEW`, `PACE_REGISTRATION_LIMIT` and `PACE_READ_LIMIT` from .env. The sample issuer is documentation only; replace it with an actual reachable provider for sign-in. Host execution must export the corresponding Authentication__Oidc__ settings explicitly.

## SPEC-003 athlete limits

| Variable | Default | Meaning |
|---|---|---|
| `RateLimiting__AthleteCreatePermits` | `60` | POST athlete requests per window and validated issuer/subject. |
| `RateLimiting__AthleteReadPermits` | `120` | GET current profile requests per window and owner. |
| `RateLimiting__AthleteUpdatePermits` | `60` | PATCH current profile requests per window and owner. |

All values must be positive. They share `RateLimiting__WindowSeconds` (default60), use independent zero-queue fixed-window policies and remain per instance. Identity limits and anonymous health routes are unchanged. Configure the hierarchical keys directly on the API process/container; no additional OIDC scope, provider credential or service is required. Native Flutter keeps SPEC-002 Authorization Code + S256 PKCE and sends the opaque ETag back as If-Match for updates.

## SPEC-004 activity limits and durable cursor keys

| Setting / environment key | Default or requirement |
|---|---|
| `RateLimiting__ActivityMutationPermits` |600 per existing positive window, shared across all activity writes/retries; Compose `PACE_ACTIVITY_MUTATION_LIMIT`. |
| `RateLimiting__ActivityReadPermits` |120 per window, shared across detail/history; Compose `PACE_ACTIVITY_READ_LIMIT`. |
| `Activities__Cursor__KeyRingPath` |Required absolute readable/writable existing directory in Production; shared durable mount across replicas. Development defaults to local persisted framework keys. Compose mounts a named development volume. |
| `Activities__Cursor__ApplicationName` |Default `PACE.<environment>`; stable within a deployment and different across environments. |
| `Activities__Cursor__ProtectionCertificatePath` |Required mounted RSA protection certificate with private key in Production; outside source/image. |
| `Activities__Cursor__ProtectionCertificatePassword` |Secret-provider value only when needed; no secret default/example. |
| `Activities__Cursor__PreviousDecryptionCertificates__0__Path` |Retained prior private-key certificate for key-ring decryption; additional entries use1,2,etc. |
| `Activities__Cursor__PreviousDecryptionCertificates__0__Password` |Corresponding secret password when needed. |

Active and prior private keys must be readable/usable. Historical decryption certificates may have expired; do not discard them or apply TLS-style current-validity checks to them. During rotation, encrypt new keys with the active certificate and retain active+prior certificates in UnprotectKeysWithAnyCertificate. Keep all key-ring entries/certificates required by existing nonexpiring cursors unless a separately reviewed retirement/re-encryption policy replaces them. A leftover unconfigured certificate file does not enable decryption.

Production validates options on startup; missing/invalid keys fail rather than falling back to ephemeral keys. The implementation uses platform-supported temporary certificate loading (default temporary key set on macOS, EphemeralKeySet on Linux). Compose remains Development, with a private persistent key directory owned by the container app user; Production must additionally mount/provide approved certificate and secrets. No protection certificate is generated by API startup or committed into the image. Framework encryption keys are generated on cursor use in the supplied persisted directory.

Activity limits use existing issuer+subject partition, zero queue and lease Retry-After. They remain per instance; database uniqueness remains global. Health and prior Identity/Athlete policies are unchanged. Offline clients back off and retry the same operation identity. No new OIDC scope/provider client/password flow is required.

## GPS tracking settings

| Configuration / environment variable | Default | Supported values |
| --- | --- | --- |
| Tracking:MaxBatchPoints / `Tracking__MaxBatchPoints` |100|1–100; new batches after accepted-receipt lookup |
| Tracking:RequestBodyLimitBytes / `Tracking__RequestBodyLimitBytes` |262144|1024–1048576 actual bytes, including chunked bodies |
| Tracking:MaxMissingRanges / `Tracking__MaxMissingRanges` |100|1–100 |
| Tracking:WriteLockTimeoutSeconds / `Tracking__WriteLockTimeoutSeconds` |5|1–30 |
| RateLimiting:TrackingMutationPermits / `RateLimiting__TrackingMutationPermits` |600|Positive; batch and completion share one policy |
| RateLimiting:TrackingReadPermits / `RateLimiting__TrackingReadPermits` |120|Positive; status and points share one policy |

The existing positive `RateLimiting:WindowSeconds` defaults60; partitions remain issuer+subject with zero queue. Point pages are fixed default100/max500; temporal tolerances remain5seconds at activity bounds and5minutes ahead of reception. No maximum offline age.

Tracking cursors reuse existing `Activities:Cursor:*` settings, durable ring and active/prior private-key certificates. No new key prefix, OAuth scope or external provider is required. Keep prior key material for decryption; no cursor expiry is introduced. See [GPS synchronization](tracking-synchronization.md).
