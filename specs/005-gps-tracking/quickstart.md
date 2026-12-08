# SPEC-005 implementation validation guide

**Updated**: 2026-12-08. Repeatable validation guide for the implemented feature. Actual command results, runtime proofs and acceptance mapping are recorded in [implementation-evidence.md](implementation-evidence.md). The316-pass SPEC004 count remains a historical baseline; it is not the final SPEC005 result.

## Prerequisites and baseline

Use the existing .NET10/Microsoft.Testing.Platform toolchain, Docker and disposable PostgreSQL18/PostGIS Testcontainers. Reuse current real signed-JWT/discovery factory and Identity/Athlete/Activity registration fixtures; no live OIDC provider tokens/private production keys. Preserve all pinned dependencies/projects and existing five migrations. From repository root:

```sh
dotnet restore Pace.sln
dotnet build Pace.sln --configuration Release --no-restore
dotnet test --solution Pace.sln --configuration Debug
```

Record actual counts/duration/warnings/failures/skips. New behavioral tests must fail meaningfully before their implementation, not pass through placeholders. Complete the plan's slice checkpoints before final verification. Run the full final restore/Release/all Debug once after focused checks, not duplicate it at every documentation step.

## Migration and configuration inspection

Implementation generates AddGpsTracking after20261203205842_AllowMultipleProcessingActivities, using Infrastructure as project and startup-project. Set ConnectionStrings__Pace to a disposable local database using existing environment documentation; do not print secrets or use a shared/production connection. The design-time factory does not need API/OIDC startup.

```sh
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
dotnet tool run dotnet-ef migrations script --idempotent --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure --output /tmp/pace-005-review.sql
dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Pace.Infrastructure --startup-project src/Pace.Infrastructure
```

Review five new Tracking tables/named PKs/checks/internal restricted FKs from data-model.md, Point4326 mapping, no spatial GiST/cross-module FK/Activity GPS collection, no previous table/migration alteration or new extension. Test fresh chain and old-five-migrations→Tracking upgrade with prior-data/PostGIS sentinel preservation. Apply explicitly only in disposable tests/local database; no startup migration or automatic destructive Down. Binary rollback preserves accepted GPS/receipt history.

Validate limits from plan.md: batch100 within hard1–100; request262144 actual bytes including chunked; missing cap100; lock timeout5s; new600/120 named rates. Reject invalid server settings at startup. Existing OIDC and Activities:Cursor keys/certificate mounts/discriminator remain required as configured; no new production key or global Data Protection provider replacement.

## End-to-end delayed route synchronization

Reuse native Authorization Code+S256 PKCE and existing explicit Identity/Athlete registration before use. No new scope/client secret/token issuance. Use owned Activity IDs/operation UUIDs and past timestamps or a controlled clock; do not post unrelated future sample dates against a real server clock.

1. Start an owned run through existing Activity endpoints. Collect observation sequence1..1001, e.g. once per second, all within a20-minute route interval. Finish the Activity using its existing lifecycle sequence and original finish occurrence→Processing. Another run may now be active while the old route synchronizes.
2. Submit valid<=100-point batches to the old Processing activity with stable device-generated batch IDs in reverse order. Intentionally withhold401–500. Batch acknowledgement200 contains activityId,batchId,acceptedPointCount,status Accepted,alreadyProcessed=false and replay header false. Location/GPS-processing success is not invented.
3. Query sync status: unique received/highest and bounded gap401–500 (plus any other true gaps). Highest does not imply completion. Send only the missing subset under a new stable batch ID; after repair, the full set is1..1001. Raw reception and observation times remain distinct.
4. Retry an accepted batch unchanged on a fresh host→same identity/count,alreadyProcessed=true,replay header true,zero additional points/memberships/root progress. Changed content under that same key409. No token/GPS payload is written to diagnostics.
5. Complete with a stable completionOperationId,expectedPointCount1001,lastSequenceNumber1001→200 Completed upload,verified1001 count and fixed completedAtUtc. Activity remains Processing; no worker/job/metrics claim. Retry same manifest on another host→original4-field summary,unchanged completion time.
6. New batch ID after Completed→409 even if all points already exist. Original accepted batch retry still200 without insertion. A different manifest/new completion ID after closure409; resend the original identity to recover an uncertain result.
7. Retrieve points in default100 pages, then change limits1/500 on continuation. Each stable sequence appears once in ascending order; coordinates/metadata unchanged,classificationReference and timeClassification reflect frozen bounds. No whole route/GPS metric computed. Foreign account/cursor/Activity substitution fails privately.

The examples above are contract smoke steps; exact shapes/codes/precedence are in contracts/behavior.md and OpenAPI. Do not store tokens in scripts/logs or treat sample coordinates as public sharing authorization.

## Q1 overlap proof on a separate owned fixture

First accept sequences1–2. Then submit a new batch identity with identical1–2 and new3–5: acceptedPointCount5,unique count grows from2 to5,only3 new point rows. Verify original reception/first-batch provenance and raw values unchanged,5 new memberships and original batch intact. An all-identical new batch while Receiving may acknowledge without increasing unique points. Exact retry adds0 and advances no timestamps/Version. Any changed existing point rejects the whole new batch including otherwise new entries; duplicate sequences within one batch invalid.

## Q2 late final interval proof

Using a controlled/past clock, accept sequence1@12:00,2@12:15,3@12:30 while Activity is InProgress from12:00 and ingestion occurs after12:30. Later synchronize Activity Finish occurrence12:20. Read back: raw observations/reception/old acknowledgement unchanged,seq3 classified OutsideFinalInterval against start12:00/finish12:20/tolerance5s. Complete expected3/last3: succeeds with all3 included in the manifest and final reference frozen. No Activity Completed transition or motion proof. A genuinely new12:30 observation after finish is known instead fails422; recognizing the old identical accepted observation is not reinsertion.

## Empty and sparse routes

- Untouched owner status/page returns logical Receiving0/0/null times/empty gaps/empty items with no row insert. After Activity Processing, explicit0/0 completion creates a Completed empty upload and zero fabricated points. A manifest0/0 against stored data conflicts.
- Upload sequence7–9 first: count3/highest9/missing1–6. Later1–3 leaves4–6. Preserve acquisition order; a timestamp contradiction with known neighbors rejects the whole incoming batch rather than reordering it.
- More than100 missing ranges must return a capped prefix/truncation. Repair the returned subset and refresh for later gaps. Test long.MaxValue as a sparse high sequence without enumerating missing integers or overflowing +/-1 arithmetic. Completion verifies the whole declared set even when feedback is truncated.
- New points outside known start/finish+/-5s or reception+5min reject; ordered offline age is otherwise unrestricted. Poor finite accuracy stays a reported sample. Pause-period points do not modify lifecycle time.

## Concurrency, fault and ownership evidence

Execute T01–T40 in testing-strategy.md. Require two hosts with explicit test-only barriers and fresh-context facts:

- Activity guard and Tracking save share backend/context/transaction. Activity terminal-first rejects a new batch; Tracking-first commit holds the shared row lock until it is durably eligible, then Activity mutation proceeds. Killing/failing that connection cannot permit a separate stale Tracking commit.
- Absent upload first-write races,20 identical batches,20 disjoint batches,20 conflicting observations and different batch IDs recognizing one identical point have correct counts/receipts/memberships/gaps. No process-local lock/sleep/reapply substitute.
- Completion versus new insertion cannot publish an unverified/growing Completed set.20 matching completion retries have one frozen outcome. Before-commit faults leave no partial batch/root/completion; after an actual commit with failed acknowledgment recovers exact accepted outcome after restart.
- Four-route real JWT/current-eligibility/ownership matrix, strict media/size/rate errors and no accepted key reservation. Contextual classification and error gaps never reveal foreign route data or raw coordinates in unauthorized/error responses/diagnostics.
- Dedicated shared cursor provider must preserve legacy-formatted Activity history tokens and current Activity purpose/settings, plus new Tracking tokens across hosts/restart and active+expired-prior key certificate rotation. Cross-purpose/owner/Activity tampering fails safely.

## Query, schema, contract and diagnostics checks

Capture actual bounded SQL/result cardinalities:<=100 exact positions,<=200 indexed neighbors,<=100 touched gaps,101 gap feedback rows,501 page rows. Inspect EXPLAIN on representative large/sparse routes. No routine route-wide point materialization,per-number gap expansion,N+1 point roundtrips or GET writes. Direct checks verify row constraints,not arbitrary cross-row truth that only the transaction/Domain boundary enforces.

Compare generated OpenAPI vs contracts/openapi.yaml: exactly4 new operations,strict request/response/default/nullable/classification fields,canonical codes,success/replay/header semantics; all existing endpoints/cursor formats/error statuses remain. Test typed incomplete details through the one shared writer,including invalid pairing/oversized range context500 before any response or Forbid side effect; shared started/aborted/double-write rules remain. No fixture/worker/private owner/Version endpoint leaks into the document.

Capture actual exported spans and logs after SafeActivityProcessor,not pre-sanitization ActivityListener events. Verify coordinate/token/SQL/raw exception sentinels absent and bounded safe outcome/count/latency metrics present. Successful owner point retrieval necessarily returns requested coordinates; privacy assertions target unauthorized/errors/diagnostics rather than banning the feature's authorized output.

## Final evidence and release handoff

After focused tests, repeat restore/Release/all Debug and final idempotent SQL/model check once. Record real counts/duration/warnings/failures/skips,new migration ID,geospatial/upgrade/same-transaction/first-row/race/actual-commit/cursor-legacy/rotation/query-plan evidence and complete T01–T40/FR001–FR040/SC001–SC014→executed test method mapping. Preserve actual baseline failures and fixes; no old316-pass claim replaces execution. Keep ADR0006 Proposed until maintainers accept it,with real implementation review date.

Production rollout requires separately approved SQL,existing OIDC/private key mounts,HTTPS/encryption,retention/deletion and backup/restore policy. No production/shared DB migration,data deletion,live-provider/key mutation,image push or deployment is authorized by running this planning guide. This guide describes verification; implementation, migrations and automated tests live in the source/test projects.

Implementation evidence is recorded in [implementation-evidence.md](implementation-evidence.md); this guide remains the repeatable procedure.
