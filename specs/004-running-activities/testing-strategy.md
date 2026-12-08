# SPEC-004 verification strategy

**Revision**: 2026-12-03. Planning only; no runtime tests executed here. Historical295/295 prior-policy evidence is archived under history/2026-11-30/quickstart.md. Establish a fresh baseline before revised tests/implementation. Preserve A01–A36 with the changed A10 and extend with R01–R12 below.

## Acceptance and requirement traceability

| ID | Scenario and required result | Requirements / success criteria |
|---|---|---|
| A01 | Active registered owner/profile starts private InProgress with device UUID and sequence1; source fields plus replay/reconciliation fields match contract. | FR001–FR004,FR028; SC001 |
| A02 | Missing/invalid/expired token401+challenge, inactive403, unregistered409, missing profile404, no implicit identities/profiles/activities. | FR001,FR026,FR029; SC010 |
| A03 | Start original201 versus exact replay200; stable original JSON/Location/calculatedAt and replay marker, one version/sequence, no extra row. | FR012–FR014; SC005–SC006 |
| A04 | Full offline start12:00/pause12:15/resume12:20/finish12:45 chain received later yields2700/300/2400 and accepted occurrence/reception audit. | FR008–FR011; SC003,SC008 |
| A05 | Pause opens one interval, resume closes it; repeated new pause/resume conflict, exact retry has no extra interval. | FR006,FR009,FR013; SC002 |
| A06 | Finish InProgress202→Processing, frozen totals/finish and processingPending; no GPS metrics/job claim. | FR007,FR018,FR028; SC012 |
| A07 | Finish Paused closes interval at finish and includes complete paused time. | FR009–FR010,FR018; SC003 |
| A08 | Discard InProgress/Paused200→Discarded; close pause, freeze at discard, no false finish timestamp; keep durable facts. | FR006,FR010,FR019; SC002,SC012 |
| A09 | Processing/Completed new mutations finalized409; Discarded/other invalid transition state409; no partial candidate mutation. Full state/action matrix. | FR006–FR007,FR024–FR025; SC002 |
| A10 | Processing permits another start when no InProgress/Paused activity exists; finish and discard release the active slot. Multiple Processing may coexist with one active. No Processing discard/auto-completion endpoint. | FR005,FR007,FR018; SC012 |
| A11 | Twenty distinct simultaneous starts across two hosts/same database: one201, nineteen slot conflicts, one newly active root+receipt, no orphan pause/operation rows; repeat with retained Processing history and count active separately from total roots. | FR005,FR016; SC004 |
| A12 | Twenty concurrent identical starts/mutations: one committed change, other equal outcomes recovered as replay, no duplicate interval/sequence/version advancement. | FR013–FR017; SC005 |
| A13 | Same scoped operation UUID with changed action/activity/sequence/time409idempotency; lexical UUID/JSON order/equivalent offset variations replay. Different identity's scope neither authorizes nor leaks. | FR014,FR021; SC006,SC010 |
| A14 | Old start/pause/finish/discard replay after later state/restart returns original snapshot; current GET remains unchanged and eligible owner is rechecked. | FR013,FR017,FR020; SC006,SC013 |
| A15 | Missing/null/nonpositive sequence422; valid N+2 gap409; missing predecessor succeeds then old rejected attempt reevaluates; unknown <=N sequence409. | FR012,FR015; SC007 |
| A16 | Two different valid operations compete at next sequence across hosts: one commit; loser409concurrency regardless of EF batch's Version/sequence/open-pause-index failure ordering; loser has no durable facts. | FR016; SC007 |
| A17 | Existing requested activity UUID (own/foreign) never reassigned; exact eligible start replay wins before occupied-slot checks; other starts409 generic identifier conflict. | FR004,FR013,FR021; SC001,SC010 |
| A18 | Negative chronology/future beyond5min/no explicit offset invalid422, equality accepted; boundary exactly5min accepted, >5min rejected. | FR008–FR011; SC008 |
| A19 | No offline-age cutoff; accepted inter-event gap>24h flagged, exactly24h not flagged; no truncation/automatic finish. | FR011,FR018; SC008 |
| A20 | Six fractional digits accepted/reload equal; seventhzero equivalent; seventhnonzero422 without write/reservation; offset equivalence; sum fractional pauses before floor and preserve elapsed=paused+moving. | FR010–FR011,FR014; SC003,SC008 |
| A21 | Read InProgress/Paused at max(now,lastOccurrence), including future-clock tolerance, with calculatedAt; repeat reads change neither root/version/journal nor reception. | FR010,FR020; SC008,SC013 |
| A22 | Detail/history after independent requests/host restart preserve accepted values/ownership/version; terminal durations frozen. | FR020,FR029–FR030; SC013 |
| A23 | Every identifier route absent/foreign404 indistinguishable, including a valid owned operation ID sent to foreign/absent target. Forged owner/body fields400. | FR002,FR021,FR026; SC010 |
| A24 |105+ rows including tied start times traverse20/page with no duplicate/missing items; correct PostgreSQL UUID order, owner isolation, empty envelope. | FR022–FR023; SC009 |
| A25 | Exact status/all states inclDiscarded, inclusive lower/exclusive upper UTC bounds, limit1/100/default20 and change limit on continuation. Invalid limit/range/filter422, unknown/duplicate query400. | FR022–FR023; SC009 |
| A26 | Tampered/malformed/foreign/filter-mismatched/version-invalid cursor422, raw oversized400; two hosts/restart decode with same keys; independent environments do not; no decryption details. | FR023,FR026; SC009–SC010 |
| A27 | Wrong JSON media415 before parsing; missing/rootnull/nonobject/unknown/duplicate/wrongtype400; required semantic omission/null/invalid timestamp422; body-reader limit413. | FR024–FR025,FR028; SC011 |
| A28 | All shared/new error categories have stable lowercase code/type/trace/query-free instance, safe grouped validation, no double document; unknown codes fail500. Preserve prior Identity400/Athlete412/428. | FR024–FR026,FR029; SC011 |
| A29 | Mutations/read429 with lease Retry-After and no accepted key reservation; positive rate options; default offline chain below limit;405Allow, health and prior feature policies unaffected. | FR027,FR029; SC011 |
| A30 | Named constraints map only documented conflicts; unrelated constraint/check stays500; actual refused DB/Npgsql transient/known EF wrapper503; no SQL/host/password leak. | FR016,FR024–FR026; SC011 |
| A31 | Fault after actual commit before acknowledgment yields safe503/abort then exact retry recovers receipt. Fault before commit leaves no root/interval/receipt; no hidden mutation retry. | FR013,FR016–FR017; SC006,SC013 |
| A32 | Fresh migration plus baseline→Identity→Athlete→Activity→policy-revision upgrade preserves all previous data/PostGIS; model no pending change; PK/FK/index/check/Version metadata inspected and direct bad rows rejected. | FR004–FR005,FR016–FR017,FR029; SC013 |
| A33 | SQL capture: owner root+at most open pause, no full accepted-journal/closed-interval load; bounded history limit+1/no N+1; matching indexes inspected on representative data. | FR022–FR023,FR030; SC009 |
| A34 | Captured logs/Activity tags/events contain no seeded tokens, private snapshots, full time payload, SQL/connection string or raw exceptions; retain safe trace/code. | FR026; SC010–SC011 |
| A35 | Generated OpenAPI vs static contract: exactly seven operations, explicit header/status/12-field DTO/body/date/sequence/cursor/security semantics, no test/completion/GPS/ETag route additions. | FR028–FR029; SC011–SC013 |
| A36 | Fresh restore/Release/all Debug suites pass, exact four-project graph and forbidden dependency/foreign-set rules; existing SPEC001–003 successful/error/auth cases pass. | FR029–FR030; SC013 |

All FR001–FR030 and SC001–SC013 map above. A passing build/checkbox is not a replacement for this behavioral evidence.

## Unit tests

Domain: all states/actions; immutable ownership/start/creation; valid complete candidate before mutation; single open interval/no overlaps; exact accumulated fractional pauses; finishing/discarding while paused; terminal immutability; nonnegative/additive seconds; equal/boundary instants. Freeze time with controlled TimeProvider in Application; Domain takes plain accepted instants.

Application: current-athlete resolver composes approved ports and returns only IDs; every known Identity failure propagates; no handler calls another handler or registers a profile. Handler ordering tests isolate ownership, static validation, accepted tuple, future rule, sequence/state and chronology. Accepted replay skips dynamic validation/current state but not eligibility/ownership. Verify cancellation and failed results do not save/publish an uncommitted candidate.

API adapter tests live in IntegrationTests so UnitTests keep existing references. Test strict UUID/scalar/timestamp presence/parser rules and safe grouped messages. Test tuple equality across equivalent accepted instants, without relying on raw request JSON hashing.

## Real infrastructure and deterministic races

Use existing signed JWT/discovery and PostGIS fixtures; no fake authentication scheme or EF InMemory substitution. Provision active/inactive/unregistered users and real profiles through current contracts. Test tokens without Identity scopes on every new method; prior Identity scopes still deny as before.

Use test-only IAthlete/current-resolver or repository decorators/barriers at specified preflight/save boundaries; independent HttpClient requests, factories and operation-local DbContexts. Force both requests to pass next-sequence/root-version preflight before saving. Never rely on sleeps to cause a race. Same-operation races must recover one journal outcome even if root/sequence/open-pause unique constraints surface first. Recheck rows/counts/version/time in a fresh context after every loser.

For commit uncertainty, a one-shot test transaction interceptor throws a transient failure *after an actual commit*; do not fake persistence success. A fresh host retries identical content and recovers the stored snapshot. A before-commit fault must show complete rollback. Hooks/fault routes stay test-only and excluded from public OpenAPI.

Cursor tests configure a shared temporary protected key ring and stable ApplicationName for two hosts; test invalid/tampered/purpose/environment/filter/owner cases, retained old keys and fresh-host decode after protection-certificate rotation with configured previous private-key certificates. Production factory configuration uses test certificates/keys in a disposable directory without committing secrets or changing live key stores.

Add an interleaved Pause/Resume load test to prove mutation hydration is one root snapshot, not two inconsistent root/child reads. Direct database tests verify all named constraints and original-Version writes, but do not claim simple CHECK constraints enforce cross-row chronological history. Accepted Domain/transaction tests prove interval/root consistency and no overlapping application-created intervals. Preserve source ownership boundaries despite shared physical database.

## Operational checks and evidence

Capture command metadata only in tests. Record root/history queries and EXPLAIN on enough representative rows to assess the indexes; small-table sequential scans alone are not a failure. Do not log production SQL, attach raw cursor keys or invent a throughput SLA. Limits remain per instance; global uniqueness remains in PostgreSQL.

Run baseline and final `dotnet restore Pace.sln`, `dotnet build Pace.sln --configuration Release --no-restore`, `dotnet test --solution Pace.sln --configuration Debug`. Generate/review idempotent SQL and has-pending-model-changes using Infrastructure as project/startup-project. Apply only to disposable test databases during automated validation. Record actual result counts/commands, A01–A36 coverage, migration review and real ADR status in quickstart.md at implementation time.

No native Flutter UI or live external-provider smoke is claimed by the design. Mobile contract requires stable operation IDs, ordered resend, reconciliation reads and honest Processing UX; existing Authorization Code with PKCE remains unchanged.


## Revised policy acceptance matrix

These are target tests, not claims of execution. Use existing fixture classes; add focused ActivityProcessingPolicyTests/ActivityPolicyMigrationTests only if grouping is clearer. Existing completed tasks must not substitute for this revision work.

| ID | Required result | Primary verification and requirements |
| --- | --- | --- |
| R01 | Finish InProgress202, then a different valid Start201 while old Processing state/totals/receipt remain unchanged. | ActivityLifecycleEndpointTests; FR005,FR007,FR018; SC012 |
| R02 | Finish Paused closes one interval and freezes totals; new Start201. | ActivityLifecycleEndpointTests; FR005,FR009–FR010; SC003,SC012 |
| R03 | Retain at least3 Processing runs plus one active run across host restart; history/details/status filtering return them privately with frozen old times. No pending-count cap or cross-run chronology rule. | ActivityProcessingPolicyTests/read/history fixtures; FR005,FR020–FR023; SC009,SC012–SC013 |
| R04 | With Processing history and an InProgress or Paused run, another distinct start409 active_activity_exists; no root/key reservation or prior-row changes. Direct database insert of second active also fails. | Endpoint and real constraint tests; FR005,FR016; SC004 |
| R05 | Two independent hosts barrier20 distinct new starts after preflight with Processing history: exactly one201 and19 conflicts, one new active root/receipt, all prior roots/receipts unchanged. | ActivityRaceTests; FR005,FR016; SC004 |
| R06 |20 identical starts with Processing history converge on one new active root/receipt and original replay outcomes; repeat after another host starts servicing requests. | ActivityRaceTests; FR013–FR017; SC005–SC006 |
| R07 | Exact old Start/Finish replay after newer active creation returns original200/202 outcome and does not mutate either root. Changed tuple under the same identity-scoped key409; foreign owner still404 before receipt disclosure. | Coordinator units and actual route/privacy tests; FR013–FR014,FR021; SC006,SC010 |
| R08 | Deterministic Finish/Start interleavings: pre-Finish active observation may409; fresh post-commit availability may201; simultaneous distinct contenders never leave two active roots. Retry rejected IDs succeeds after slot release. | Two-host barriers, no sleeps; FR005,FR016; SC004,SC007 |
| R09 | Inject transient fault before actual Finish commit: safe503/abort, old root stays active, pause/sequence/Version/receipt unchanged. New Start409 reserves no keys; after successful Finish its same rejected Start IDs may201. | Extend ActivityCommitUncertaintyTests; FR013,FR016–FR017; SC006,SC013 |
| R10 | Inject fault after actual Finish commit: safe503/abort, frozen old receipt persisted once; different Start201; fresh-host identical Finish replay202 with newer active untouched. | Actual transaction interceptor, no simulated persistence success; FR013,FR016–FR018; SC006,SC012–SC013 |
| R11 | Upgrade previous AddRunningActivities database to new policy migration with actual accepted old receipts; compare all original IDs/owners/versions/timestamps/snapshots/pauses before/after. New predicate allows multiple Processing+one active, rejects second active, preserves schemas/PostGIS and has no model drift. Fresh full chain also passes. | ActivityPersistenceTests/ActivityPolicyMigrationTests; FR005,FR016–FR017,FR029; SC013 |
| R12 | Compatible disposable data reverses/reapplies; incompatible multiple Processing or Processing+active refuses Down with no deleted/changed roots/receipts, no missing revised index and no removed migration-history entry. | Controlled transactional downgrade tests; FR004,FR017,FR029; SC013 |

## Focused change and regression instructions

- Rename port fakes and both ActivityRaceTests decorators to HasActiveAsync. Change only superseded Processing-blocks-start assertions. Preserve terminal mutation matrix: Processing is not active but remains closed to new ordinary lifecycle commands.
- Existing race tests that count every owner's root as1 must distinguish new candidate/active rows from retained Processing fixtures. Inspect counts, versions and receipt contents in fresh contexts after every loser.
- ActivityFinalAcceptanceTests must stop assuming exactly4 applied migrations. Assert the expected ordered migration IDs/new policy migration; preserve its prior-feature/PostGIS sentinel checks.
- Extend existing Start-only commit faults to real Finish commits as R09/R10. Require new host/read context after fault, not fake repository success.
- Query capture after revision should show active availability excluding Processing, bounded owner history and no journal/closed-pause loads. Inspect EXPLAIN on representative active/Processing mixes; small-fixture sequential scan alone is not a failed SLA.
- Compare generated OpenAPI to revised static contract. Operations/status sets/headers/required fields must match the old shapes; policy descriptions must not claim Processing blocks starts. Preserve current JWT eligibility and RFC-compatible Problem Details single-writer/privacy suites, including401/403/404/405/413/415/422/429/500/503 and relevant headers.
- R01–R12 supplement, rather than replace, A01–A36/FR001–FR030/SC001–SC013. No new latency, load or uptime SLA is implied. Required final commands and evidence capture are in quickstart.md.
