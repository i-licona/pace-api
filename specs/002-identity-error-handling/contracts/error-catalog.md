# Error contract and mapping catalog

All generated error bodies use application/problem+json. Fields: type (absolute URI), title (safe stable category title), status (actual HTTP integer), detail (safe allowlisted explanation), instance (request path without query), traceId (HttpContext.TraceIdentifier), errorCode (stable lowercase snake_case). Type is `urn:pace:problem:<errorCode>`; this document defines those identifiers. Clients must tolerate additional extensions and new codes; unknown code falls back to status. No stack, exception, SQL, credentials, attempted input or token in extensions.

Validation adds errors: object of field-name → nonempty message array, and validationErrors: array of {field,code,message}. The root field key is `$`. Example:

```json
{"type":"urn:pace:problem:validation_failed","title":"Validation failed","status":400,"detail":"Correct the indicated fields.","instance":"/api/v1/identity/registrations","traceId":"request-reference","errorCode":"validation_failed","errors":{"displayName":["Display name must contain 1 to 100 characters."]},"validationErrors":[{"field":"displayName","code":"display_name_length","message":"Display name must contain 1 to 100 characters."}]}
```

## Explicit mappings

| Source / application ErrorKind | Status | errorCode | Response owner / safe title |
| --- | --- | --- | --- |
| Application Validation / FluentValidation result; known validation exception compatibility path | 400 | validation_failed | Result mapper / Validation failed |
| BadHttpRequestException 400; bodyless binding 400; missing body | 400 | invalid_request | Exception handler or status pages / Invalid request |
| JWT absent/invalid/expired; direct Challenge | 401 | authentication_required | Authorization result handler or status pages / Authentication required |
| Authorization policy denial; direct Forbid; application Forbidden | 403 | access_denied | Authorization result handler or result mapper / Access denied |
| Application Forbidden, code identity_disabled | 403 | identity_disabled | Result mapper after Forbid / Account disabled |
| Application NotFound; specific domain ResourceNotFoundException if introduced for an actual use case | 404 | resource_not_found | Result mapper or exception mapper / Resource not found |
| Unmatched route, bodyless 404 | 404 | endpoint_not_found | Status pages / Endpoint not found |
| Routing/bodyless method rejection | 405 | method_not_allowed | Status pages / Method not allowed; retain Allow |
| Application Conflict; allowlisted domain BusinessConflictException | 409 | conflict | Result or exception mapper / Operation conflicts with current state |
| Application Conflict, code identity_registration_required | 409 | identity_registration_required | Result mapper / Identity registration required |
| Known EF concurrency conflict translated in Infrastructure | 409 | concurrency_conflict | Application result mapper / Concurrent update conflict |
| BadHttpRequestException/bodyless 413 | 413 | payload_too_large | Exception handler or status pages / Payload too large |
| BadHttpRequestException/bodyless 415 | 415 | unsupported_media_type | Exception handler or status pages / Unsupported media type |
| Application RuleViolation; allowlisted DomainRuleViolationException | 422 | business_rule_violated | Result or exception mapper / Business rule violated |
| RateLimiter rejection; bodyless 429 | 429 | rate_limit_exceeded | OnRejected or status pages / Request limit exceeded; retain Retry-After |
| Known transient identity persistence outage translated to Application Unavailable | 503 | service_unavailable | Result mapper / Service temporarily unavailable |
| Explicit bodyless 503 | 503 | service_unavailable | Status pages / Service temporarily unavailable |
| Unhandled exception, unknown error result, unclassified database exception | 500 | internal_error | Global handler or fail-closed result mapper / Unexpected server error |
| Other bodyless 400–599 | Original status | http_error | Status pages / Request failed; sanitized standard reason only |

Only explicitly catalogued application codes may override a category's default code. Application errors carry no HTTP status or ProblemDetails; the table is implemented solely in Api. Domain exception names above are mapping contracts, introduced only where the corresponding invariant/use case actually needs them; use test-fixture fault injection to verify mappings, never production fault endpoints. Application ValidationException compatibility, if used, is a PACE-owned typed exception; FluentValidation should normally return a result. No blanket mapping of ArgumentException, UnauthorizedAccessException, InvalidOperationException or DbUpdateException to client errors.

## Header and body rules

- 401: preserve the default Bearer WWW-Authenticate challenge; IncludeErrorDetails=false avoids raw validation diagnostics. No cookie login redirects.
- 403 scope denial: Bearer error="insufficient_scope" and required scope only when known from a named scope policy. Other 403 outcomes need no invented scope challenge.
- 405: preserve routing's Allow values. 429: preserve lease-derived Retry-After; omit if unavailable. Generated errors: Cache-Control: no-store.
- HEAD: same status/content type and applicable headers, no serialized body. No body for disallowed statuses or disconnected/started responses.
- Status pages are a fallback, not a body replacement engine. `/health/ready` uses the central responder directly for 503 service_unavailable with traceId, exposing no connection details; its healthy 200 application/json payload stays unchanged. This explicitly approved change replaces the old unhealthy health body.
- Rejections before the managed ASP.NET pipeline (proxy, TLS, Kestrel parsing/size enforcement) cannot be guaranteed by IExceptionHandler/status pages; gateway/server configuration is a deployment responsibility. Integration tests distinguish managed-pipeline 413 from server-level connection rejection.
- Errors use deterministic JSON regardless of Accept. Request Content-Type is still validated independently. A successful response's content negotiation is unaffected.
