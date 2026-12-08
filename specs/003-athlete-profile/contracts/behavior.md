# SPEC-003 public and application-boundary behavior

## Success contracts

| Operation | Authentication/eligibility | Success |
| --- | --- | --- |
| POST /api/v1/athletes | Existing trusted Bearer token; active registered local owner; no existing profile | 201, Location /api/v1/athletes/me, current ETag, Cache-Control no-store, complete private profile JSON |
| GET /api/v1/athletes/me | Same owner eligibility | 200, current ETag, Cache-Control no-store, same JSON; never writes |
| PATCH /api/v1/athletes/me | Same owner eligibility and exact current If-Match | 200, current/new ETag, Cache-Control no-store, complete JSON; no-op retains version/time |

Fields in success JSON: id, username, displayName, heightCm, weightKg, preferredDistanceUnit, createdAtUtc, updatedAtUtc. Nullable measurements are returned as explicit null when absent. Do not return identityId, stored Version, provider subject/issuer, EF metadata or navigation properties. Date/time values are UTC RFC3339 strings. Athlete displayName edits do not mutate Identity displayName.

## Field-presence contract

| Input | Create | Patch |
| --- | --- | --- |
| username/displayName omitted | 422 validation_error | Preserve |
| username/displayName null | 422 validation_error | 422 validation_error |
| heightCm/weightKg omitted | Store null | Preserve |
| heightCm/weightKg null | Store null | Clear |
| unit omitted | Kilometers | Preserve |
| unit null/unknown string | 422 validation_error | 422 validation_error |
| unknown/duplicate field, id/identityId/version supplied | 400 invalid_request | 400 invalid_request |
| root null, array/nonobject, invalid JSON, missing body | 400 invalid_request | 400 invalid_request |
| well-formed empty object | 422 validation_error | 422 validation_error |
| wrong JSON field type | 400 invalid_request | 400 invalid_request |

Only application/json is accepted for write bodies; other content types are415. Raw decimal lexical scale must be <=2; 82.50 is valid,82.500 is rejected422 without rounding. Unit strings are exactly Kilometers/Miles (case-sensitive). Username ASCII uppercase is normalized; whitespace is rejected, never trimmed. Application validators emit safe camelCase field names and existing errors/validationErrors extensions without attempted measurement/name values.

## Revision semantics

Canonical strong ETag example: `"athlete-0123456789abcdef0123456789abcdef"`. The token includes only the random version, not the profile/owner identity. Compare opaque text ordinally; GUID parser permissiveness does not change the contract.

| PATCH selector on an otherwise valid eligible existing profile | Outcome |
| --- | --- |
| Header absent | 428 precondition_required |
| Header present but empty/invalid entity-tag syntax | 400 invalid_request |
| If-Match: * | 400 invalid_request: supported HTTP syntax, but not an exact-revision request accepted by this API |
| Multiple values / entity-tag list | 400 invalid_request: deliberately unsupported API selector |
| A syntactically valid weak tag, including weak spelling of current token | 412 athlete_concurrency_conflict: strong comparison cannot match |
| A well-formed unknown/noncanonical-case strong tag | 412 athlete_concurrency_conflict |
| Exact current canonical strong tag | Attempt atomic update/no-op verification |
| Exact token that became stale during persistence | 412 athlete_concurrency_conflict, no silent overwrite |

No-op requires the same valid precondition and final repository check as a real change, but changes no field/version/time. Existing profile absence returns404 before revision evaluation. Field validation422 precedes evaluating a revision condition; authentication/eligibility/binding precedence is specified in plan.md. No public conditional GET/304 support or ETag-based authorization is added.

## Error catalog delta

All errors use the existing centralized RFC9457/RFC7807-compatible shape and writer. Type is urn:pace:problem:<errorCode>; traceId stays HttpContext.TraceIdentifier, instance excludes query text. Never use exception.Message to select codes/statuses.

| Application category / code | HTTP | Safe title |
| --- | --- | --- |
| NotFound / athlete_not_found | 404 | Athlete profile not found |
| Conflict / athlete_already_exists | 409 | Athlete profile already exists |
| Conflict / username_already_taken | 409 | Username already taken |
| Validation / validation_error | 422 | Validation failed |
| PreconditionRequired / precondition_required | 428 | Profile revision required |
| PreconditionFailed / athlete_concurrency_conflict | 412 | Athlete profile changed |
| Validation / invalid_request for malformed/unsupported selector | 400 | Invalid request |

Shared authentication_required401, access_denied403, identity_disabled403, identity_registration_required409, invalid_request400, unsupported_media_type415, payload_too_large413, rate_limit_exceeded429, service_unavailable503 and internal_error500 retain SPEC-002 behavior. Identity validation_failed400 is not remapped. Preserve WWW-Authenticate, Allow and lease-derived Retry-After as applicable. No ETag/new version is emitted on failed mutations; the client obtains a fresh authorized GET to reconcile.

## Identity/application boundary

ICurrentIdentityResolver belongs to Application.Identity and returns Result<Guid> using existing actor/store contracts. All athlete handlers resolve it once for eligibility before business/storage work; they do not read claims or private Identity tables. No endpoint accepts identityId and no repository uses a client-provided owner. Missing identity409 and disabled identity403 propagate unchanged. No new provider scopes or auth configuration are needed for the authenticated-active-owner model.

IAthleteRepository has a concrete aggregate purpose; ownership and original version are mandatory inputs to mutation paths. Storage layer maps only named ux_athletes_identity_id / ux_athletes_username and actual EF concurrency failures to known business errors. No username availability/search endpoint, identity update or shared database entity is exposed by these contracts.
