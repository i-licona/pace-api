# ADR-0006: Atomic GPS ingestion, cross-module eligibility and bounded synchronization

**Status**: Proposed
**Date**: 2026-12-03
**Decision owner**: PACE maintainers
**Affected specifications**: SPEC005, preserving SPEC001–004 and their active-run/error/cursor contracts.

## Context

Offline GPS arrives out of order and may be retried after lost acknowledgements. The user chose Q1 identical existing observations may be recognized by new batches without reinsertion,with acknowledgement count distinct from unique route count. Q2 retains observations accepted before a final interval exists,classifies later contradictions and permits a complete manifest. Tracking cannot query/modify private Activities persistence,bypass current ownership or complete Activity processing. New ingestion must not commit on stale pre-terminal eligibility.

## Decision

Use four existing projects/pins and one AddGpsTracking migration with five Tracking-owned tables: small upload root,immutable raw points,accepted batches,batch-point memberships and incremental maximal missing ranges. Reuse PostGIS/spatial plugin; Infrastructure maps NTS geometry(Point,4326),longitude X/latitude Y. No spatial proximity index or GPS-derived metric. Domain/Application remain plain values/ports.

A public Application.Activities.IActivityTrackingAccess owns the foreign Activity read/lock. Tracking executor creates one operation-local context/transaction and constructor-injected scoped Infrastructure context binding shared with the Activities adapter and Tracking repository. Guard Activity FOR SHARE,then upload FOR UPDATE,then bounded child changes. The Application callback makes Domain decisions; the executor alone saves/commits and disposes/clears before recovery. No separate-connection lease,global/static ambient context,Service Locator or general UnitOfWork framework. Reads use a single read-only snapshot and never create business state.

Canonical exact identity is typed sequence/coordinate/metadata/time membership,not hash-only or duplicated GPS JSON. Track all recognized entries per batch but insert each activity/sequence point once. Root count/highest and bounded touched missing intervals update atomically. Verify count=highest=declaredN and no gaps for completion,including explicit0/0. Same locks prevent insertions crossing a completed manifest. No accepted receipt TTL or hidden mutation retry.

Q2 classification is contextual point-page projection,not a raw mutation/changed acknowledgement. Freeze final start/finish/tolerance on Completed upload;include retained outliers in the exact manifest dataset while denying that they prove valid movement. Tracking Completed is independent from Activity Processing/Completed; no worker/job is claimed.

Extend the existing shared error path with optional typed Application error details and exact API allowlisting for bounded incomplete-range context. Normalize invalid code/detail pairs before response/Forbid effects. Keep IProblemDetailsService as the only writer. Extract existing private cursor provider construction into an API-only concrete provider while preserving legacy Activity configuration/payload/purpose and prior certificate decryption; give Tracking a distinct purpose. No global auth provider replacement or new key secret.

## Alternatives considered

A stale read/recheck or separate-transaction Activity lease cannot guarantee commit-time eligibility. Direct foreign set queries violate module ownership. Process locks do not cover replicas. Unique point keys alone do not protect completion/count/gap state. A generic UnitOfWork/event bus,automatic serializable retries or new broker adds unnecessary behavior. Raw JSON/hash-only comparison misclassifies semantic equality or stores redundant GPS. One batch_id per point cannot express Q1 overlap. Per-missing-number rows or route-wide routine scans violate boundedness. Mutating accepted outliers,blocking otherwise complete Q2 manifests or inventing Activity completion contradicts user decisions. Geography mapping is a reasonable alternative but has no present distance/proximity requirement; geometry preserves the raw coordinate representation directly.

## Consequences

The concrete scoped executor/context holder adds coordination specifically to satisfy the same-transaction cross-module requirement;it does not permit arbitrary module access. Batch/completion work for one activity serializes;different activities remain independent. Bounded request/lock/range/page limits and permanent accepted history are explicit tradeoffs. Missing intervals/memberships grow with retained observations but routine work is bounded by the current batch/page/range prefix. SQL checks enforce row facts;Domain plus serialization governs cross-row consistency and must have real multi-host tests.

Production SQL rollout is explicit;five historical migrations remain untouched. Binary rollback retains sensitive GPS/receipt data;destructive Down/deletion requires a separate decision. Existing privacy/TLS/encryption/retention/backup/key requirements remain. No release capacity SLA,spatial analytics,mobile GPS acquisition or SPEC006 processing is delivered here.

## Sources and verification status

[PostgreSQL18 row locking](https://www.postgresql.org/docs/18/explicit-locking.html),[EF transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions),[Npgsql spatial mapping](https://www.npgsql.org/efcore/mapping/nts.html),[PostGIS Point axes](https://postgis.net/docs/ST_Point.html) support the underlying framework semantics. The precise port/session/gap/membership architecture is a project-specific design inference. [Plan](../../specs/005-gps-tracking/plan.md),[model](../../specs/005-gps-tracking/data-model.md),[testing strategy](../../specs/005-gps-tracking/testing-strategy.md) and[validation guide](../../specs/005-gps-tracking/quickstart.md) define the proposed implementation/evidence.

Design only;no production code,migration or runtime test executed. Maintainer acceptance and implementation review have not occurred. This ADR remains Proposed;all previous ADR statuses are preserved.

## Implementation notes

The implementation first locks an existing upload so exact retained replay issues no Tracking DML; absent uploads retain INSERT ON CONFLICT followed by a fresh FOR UPDATE SELECT. Two conventional B-tree indexes support non-PK-prefix internal FKs on point first-batch and membership point references. The dedicated cursor provider preserves legacy Activity purpose/payload/key settings and adds a separate Tracking purpose; it does not replace the global authentication provider. This ADR remains Proposed.
