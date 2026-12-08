# SPEC-005 implementation evidence

Started:2026-12-04. Completed:2026-12-08. Implementation and disposable-infrastructure validation completed; no production/shared database migration or deployment performed.

## Baseline (T001)

- `dotnet restore Pace.sln`: passed, existing packages up to date.
- `dotnet build Pace.sln --configuration Release --no-restore`: passed, zero warnings/errors.
- `dotnet test --solution Pace.sln --configuration Debug`: passed:316 succeeded,0 failed,0 skipped;1m24.536s. Unit655ms, Architecture737ms, Integration1m24.320s.
- SDK10.0.403, runtime10.0.14; Docker29.9.2 available. Existing Testcontainers PostgreSQL18/PostGIS3.6 image is used.
- requirements.md:16/16 checked; unchanged. No extension hooks configured. No Git repository was initialized.

## Analysis refinements

Implementation incorporates explicit Application unit coverage, confines HTTP binding to shape/transport limits before owned validation, and records evidence here with a link from quickstart.md. Approved spec/source/checklist remain unchanged.

## Foundation verification (2026-12-06)

- Error mapping TDD:9 cases initially failed (500 instead of required422/413/409); the same9 passed after mappings.
- Focused Tracking integration suite:16/16 passed (11.256s), including real FOR SHARE blocking a normal non-key Activity UPDATE, current-transaction identity, unchanged persisted Activity, foreign ownership, cancellation, single response write and unsafe details normalized before Forbid.
- Architecture suite:12/12 passed, including Tracking inner-layer/spatial/foreign aggregate guards.
- TrackingRaceGate and TrackingFaultInterceptor provide deterministic boundary pauses and before/after actual commit fault injection; full Tracking executor/receipt use remains pending US1.
- No Tracking routes or migration have been introduced yet.

- Tracking configuration TDD:8 invalid-bound cases first failed because the host accepted them, then the expanded focused suite passed24/24 (10.083s). Limits are validated on startup;600/120 named policies and tracking.self reuse existing trust/partition/response handling.
- Public Activities contract, owned snapshot and focused plain Tracking read/write ports are implemented without HTTP/EF/NTS types. Operation scope uses explicit binding and synchronization to reject competing bindings.

## Foundation checkpoint

- Release build after all foundation contracts/adapters: passed,0 warnings/0 errors.
- Full Debug regression after foundation changes:342/342 succeeded,0 failed/0 skipped;1m29.505s (Integration1m28.842s).
- T001–T009 complete. T002 reuses existing ActivitySqlCapture/exported trace/certificate/signed-host fixtures rather than duplicating them; TrackingRaceGate supports read/write snapshot boundaries and TrackingFaultInterceptor distinguishes actual commit from rollback.
- Tracking routes/schema/receipts and US1 onward remain pending.

## US1 focused evidence (2026-12-06)

- Domain/Application Tracking unit tests:28/28 passed (1.602s), covering canonical tuples, precision, bounds, Q1, sparse Int64 ranges, chronology, old-outlier recognition and handler admission/replay/no-stage/cancellation order.
- Tracking integration suite:38/38 passed (17.136s) before the added20-request first-root concurrency case; full regression including that case is running.
- Spatial tests persist100 observations including±90/±180 and original decimal coordinates, verify ST_NDims=2/SRID4326, immutable first-batch provenance across all-overlap acceptance and zero Version/reception advance on exact replay.
- Before/after actual commit fault tests recover exactly one batch/point/membership on independent-host explicit retry. Before commit returns503 without accepted effect; after commit recovers retained receipt.
- Invalid syntax/coordinates and101-point rejection preserve absent root/key; repaired requests reuse the same rejected batch key. Foreign and absent targets return the same404 before business validation.
- New AddGpsTracking migration plus current model snapshot generated; idempotent SQL reviewed at /tmp/pace-005-review.sql. Pending-model check passes. All10 historical migration source/designer files retain original SHA256 values. Two EF internal-FK support indexes are documented in plan/data-model.
- Existing Activity OpenAPI regression test now isolates its seven promised lifecycle operations while rejecting paths outside the combined SPEC004/SPEC005 contracts; all original lifecycle schema/status/header comparisons remain.

- Full US1 regression:385/385 passed,0 failed/0 skipped (1m31.325s); includes20 identical first batches with one accepted batch/point/membership. An earlier run detected three legacy test factories missing UseNetTopologySuite; their provider configuration now matches production, without weakening assertions.
- SQL/model review confirms only five new Tracking tables, restricted internal FKs and documented B-tree support; no old table/index/migration changed.

- Final US1 validation additions:12/12 request-validation integration cases passed (12.209s), including declared/undeclared Content-Length (chunked)413 with same-key repair, anonymous401/challenge, disabled403, missing profile404 and unregistered409, without Tracking writes.
- T010–T025 marked complete after the full385-pass regression and focused additions. US1 is the ingestion increment only; SPEC005 is not complete.

## US2 focused evidence (2026-12-06)

- Three status acceptance tests initially failed404 before implementation, then passed3/3 after the read-only query was added.
- Expanded Tracking integration suite:47/47 passed (19.464s), including1–1000 reverse batches/repair/restart with a newer active run unchanged,200 gaps truncated100 and exposed after repair, sparse long.MaxValue, empty write-free logical status and a deterministic concurrent Finish+upload snapshot.
- The snapshot barrier pauses after the Activity read and before root retrieval; another request finishes the run and inserts the next point. The paused response retains old count/final-reference together; the next read observes both committed changes. No sleeps trigger races.
- Status uses only route UUID syntax/owned lookup, so no redundant semantic validator was introduced. Domain/Application gap feedback and no-row behavior also have unit tests.

- Expanded Domain/Application Tracking unit suite:31/31 passed (1.157s), including status cap+1 and no-gap-query on an absent upload. Architecture checkpoint follows before US3.

- US2 architecture checkpoint (2026-12-07):12/12 passed (915ms). T026–T030 complete; US3 race/recovery verification now underway.

## US3 verification (2026-12-07)

- Replay-without-DML test first failed on INSERT ON CONFLICT DO NOTHING. Existing roots are now selected/locked first; only absent roots use INSERT ON CONFLICT followed by a fresh lock SELECT. The same transaction/lock order and registered canonical evidence are preserved.
- Tracking integration suite expanded to58/58 passed, including20 disjoint,20 identical-point/different-ID and20 conflicting-point submissions across independent hosts; terminal-first Discard denies new ingestion without provisional state; real guard lock timeout409 permits same-key retry.
- Exact replay survives lower soft limits, canonical numeric/offset/null spelling and reordered points. Changed sequence/coordinate/time/metadata conflicts. Corrupt membership counts and unknown retained outcome versions fail500. Cancellation during Save rolls back provisional root/children, then explicit retry has one effect. A real refused database connection returns safe503.

- Final US3 integration suite:67/67 passed. Added explicit Version/deadlock/unknown unique/FK/CHECK/batch-member-receipt mappings and actual pg_terminate_backend of the guard connection:503 with no provisional root, then one successful explicit retry.
- The impossible named point-PK failure with no stored point first failed the expected500 check; recovery now fails closed instead of assuming a409 race. Other known constraint/race mappings passed without blind retries; fault interceptors fire only once and rejected keys are reusable.

- US3 checkpoint:Release build passed,0 warnings/0 errors. T031–T034 complete; full manifest completion is next.

## US4 checkpoint (2026-12-07)

- Basic manifest tests first failed404, then passed4/4. Expanded domain/Application Tracking unit suite41/41 passed.
- Completion concurrency suite5/5 passed:20 exact completion retries, actual before/after commit faults and both deterministic insertion/completion lock orders.
- Full focused Tracking integration77/77 passed, including Q2: old acknowledged outlier survives an earlier Finish, new out-of-bounds point rejects, manifest includes old count and freezes final bounds without changing Activity.
- T035–T040 complete. Privacy/observability and protected point pagination remain pending.

## US5 checkpoint (2026-12-07)

- Privacy test initially failed because no Tracking metric measurements existed. BCL Meter instrumentation is now registered with OpenTelemetry; labels are only bounded operation/outcome, never IDs or locations. Inserted-point counts record confirmed new acceptances; counters are observability signals rather than an exactly-once durable ledger.
- Focused Tracking integration82/82 passed (39.397s): actual exported traces/logs/metric labels, mutation429/Retry-After and reusable rejected key, independent read limit, all three current operations' anonymous/foreign/unregistered/profile-less admission, plus all earlier integrity regressions.
- T041–T045 complete for current operations; T053 repeats the matrix with point retrieval.

## US6 checkpoint (2026-12-08)

- Eight point-page acceptance cases failed404 before implementation; page-size100/500/1,1001 stable points, independent-host continuation and invalid input then passed.
- Shared API-only cursor provider preserves Activity legacy payload/purpose/settings. Tests decode a manually legacy-formatted token, reject cross-purpose/owner/activity tokens and verify old/new Tracking tokens through expired-prior certificate rotation. The new token's key ID equals the newly created key, rather than accidentally reusing an old key.
- Tracking integration96/96 passed after OpenAPI/query-bound additions. Generated OpenAPI separately passed comparison against all4 operations/status sets,13 schema property/required sets, authentication and headers.
- Full integration suite362/362 passed before the final additional boundary/elegibility checks, including old Activity cursor regressions and isolated five→six migration upgrade preserving Identity/Athlete/Activity/accepted receipt facts. Physical check/FK/PK/NaN/Infinity tests passed.
- T046–T053 complete; final cross-cutting acceptance remains pending.

## Final acceptance traceability

The following named automated tests exercise the quickstart flows on disposable PostGIS and signed-JWT hosts. This is automated flow verification, not a live-provider/production deployment or a claim of manual curl execution. Existing Identity/Athlete/Activity HTTP, cursor, migration, started/aborted/writer and layer regressions are additionally covered by the full solution run.

| Scenario | Requirements / success criteria | Executed test methods |
| --- | --- | --- |
| T01 | FR001–FR002,FR035,FR038; SC011–SC012,SC014 | TrackingAuthorizationTests.Every_operation_requires_current_admission_and_hides_foreign_receipts |
| T02 | FR002,FR016,FR018,FR030; SC011 | TrackingAuthorizationTests.Every_operation_requires_current_admission_and_hides_foreign_receipts; TrackCursorCompatibilityTests.Legacy_activity_payload_and_purpose_survive_shared_provider_extraction |
| T03 | FR015,FR020,FR035–FR036; SC001,SC012 | UploadTrackBatchValidationTests.Invalid_requests_leave_no_root_points_or_accepted_key; TrackingLifecycleEligibilityTests.Unsupported_media_and_ordinary_method_status_share_safe_problem_details_and_headers |
| T04 | FR015,FR018,FR036; SC001 | TrackSpatialPersistenceTests.Hundred_point_geographic_batch_round_trips_and_overlaps_preserve_first_provenance; UploadTrackBatchValidationTests.Ownership_precedes_semantic_validation_and_declared_count_overflow_reserves_no_key |
| T05 | FR006–FR007; SC002 | TrackPointTests.Coordinates_preserve_axis_and_precision; TrackSpatialPersistenceTests.Hundred_point_geographic_batch_round_trips_and_overlaps_preserve_first_provenance; TrackingConstraintTests.Physical_database_constraints_reject_invalid_location_metadata_keys_and_references |
| T06 | FR008–FR010; SC002 | TrackPointTests.Invalid_metadata_is_rejected; TrackSpatialPersistenceTests.Hundred_point_geographic_batch_round_trips_and_overlaps_preserve_first_provenance |
| T07 | FR012,FR017–FR018; SC003 | TrackPointTests.Equivalent_offsets_and_signed_zero_are_equal_without_rounding; TrackReceiptRecoveryTests.Canonical_numeric_offset_and_null_spelling_replays_but_changed_fields_conflict |
| T08 | FR023–FR025,FR033; SC010–SC011 | TrackSynchronizationStatusTests.Untouched_owned_activity_has_logical_receiving_progress_without_a_write; GetActivityTrackTests.Empty_page_is_write_free_and_oversized_cursor_is_transport_validation |
| T09 | FR006,FR020,FR022; SC001 | UploadTrackBatchValidationTests.Invalid_requests_leave_no_root_points_or_accepted_key; UploadTrackBatchTests.A_conflicting_point_rejects_the_whole_new_batch |
| T10 | FR016–FR018,FR022; SC003,SC013 | TrackReceiptRecoveryTests.Exact_replay_performs_no_tracking_DML_and_survives_lowered_soft_limit; TrackReceiptRecoveryTests.Canonical_numeric_offset_and_null_spelling_replays_but_changed_fields_conflict |
| T11 | FR019–FR022; SC003 | UploadTrackBatchTests.Accepted_batch_replays_and_q1_recognizes_old_points_without_reinserting; TrackUploadTests.Q1_recognizes_two_old_points_and_inserts_only_three |
| T12 | FR011,FR019–FR020; SC001,SC004 | TrackBatchTests.Duplicate_sequences_are_invalid_even_when_tuples_are_identical; UploadTrackBatchTests.A_conflicting_point_rejects_the_whole_new_batch |
| T13 | FR011,FR021; SC005 | TrackSynchronizationStatusTests.Reverse_batches_repair_the_initial_gap_without_resending_the_route; CompleteTrackUploadTests.Missing_manifest_data_has_safe_gap_feedback_and_rejected_identity_can_be_reused_after_repair |
| T14 | FR012–FR013; SC005 | TrackUploadTests.Time_tolerances_are_inclusive_without_an_offline_age_cutoff; TrackUploadTests.Final_upper_tolerance_is_inclusive_to_the_microsecond |
| T15 | FR012,FR020–FR021; SC001,SC005 | TrackUploadTests.Conflicting_tuple_or_neighbor_time_leaves_the_root_unchanged |
| T16 | FR003,FR005,FR010,FR038; SC009 | TrackingLifecycleEligibilityTests.Ingestion_and_completion_follow_distinct_lifecycle_admission_without_mutating_activity; TrackSynchronizationStatusTests.Reverse_batches_repair_the_initial_gap_without_resending_the_route |
| T17 | FR003–FR005,FR022; SC004,SC009,SC013 | TrackingFoundationTests.Owned_activity_lock_blocks_normal_updates_until_the_bound_transaction_ends; TrackBatchConcurrencyTests.Terminal_transition_before_the_owned_lock_rejects_the_batch_without_provisional_state; TrackBatchConcurrencyTests.Losing_the_actual_guard_connection_aborts_the_same_write_transaction |
| T18 | FR016–FR022,FR032; SC003–SC005 | UploadTrackBatchTests.Twenty_identical_first_batches_have_one_durable_effect; TrackBatchConcurrencyTests.Independent_hosts_serialize_new_batch_identities_without_overwriting_observations |
| T19 | FR011,FR019–FR022; SC003–SC004 | TrackBatchConcurrencyTests.Independent_hosts_serialize_new_batch_identities_without_overwriting_observations |
| T20 | FR018,FR022,FR039; SC013 | TrackSpatialPersistenceTests.Explicit_retry_after_before_or_after_actual_commit_has_one_durable_batch; TrackReceiptRecoveryTests.Cancellation_during_save_rolls_back_the_provisional_root_and_all_child_facts |
| T21 | FR023–FR025; SC005–SC006 | TrackSynchronizationStatusTests.Reverse_batches_repair_the_initial_gap_without_resending_the_route |
| T22 | FR024,FR040; SC006 | TrackSynchronizationStatusTests.More_than_a_hundred_ranges_are_capped_and_later_repair_reveals_the_rest; TrackSynchronizationStatusTests.Sparse_Int64_max_has_one_bounded_missing_range; MissingSequenceRangeTests.Repairing_the_last_gap_position_below_Int64_max_does_not_overflow |
| T23 | FR026–FR027,FR029,FR032; SC007 | TrackingLifecycleEligibilityTests.Ingestion_and_completion_follow_distinct_lifecycle_admission_without_mutating_activity; TrackCompletionTests.Exact_count_highest_and_no_gap_prove_completion_without_materializing_points |
| T24 | FR024,FR026,FR029,FR035; SC006–SC007,SC012 | CompleteTrackUploadTests.Invalid_manifest_is_semantic_validation_without_provisional_or_accepted_state; CompleteTrackUploadTests.Missing_manifest_data_has_safe_gap_feedback_and_rejected_identity_can_be_reused_after_repair; CompleteTrackUploadTests.Truncated_gap_feedback_never_allows_false_manifest_completion |
| T25 | FR025,FR028; SC007 | CompleteTrackUploadTests.Explicit_empty_manifest_completes_once_without_fabricated_observations |
| T26 | FR018,FR030–FR031; SC008,SC011,SC013 | TrackCompletionConcurrencyTests.Twenty_matching_completions_converge_and_old_batch_replay_stays_read_only; CompleteTrackUploadHandlerTests.Accepted_replay_precedes_new_activity_eligibility_and_keeps_original_completion_time |
| T27 | FR018,FR030–FR032; SC008 | TrackCompletionConcurrencyTests.Twenty_matching_completions_converge_and_old_batch_replay_stays_read_only |
| T28 | FR022,FR026,FR032; SC008 | TrackCompletionConcurrencyTests.Completion_and_insertion_share_one_serialization_boundary |
| T29 | FR030–FR032,FR039; SC008,SC013 | TrackCompletionConcurrencyTests.Completion_survives_before_or_after_real_commit_interruption |
| T30 | FR013–FR014,FR026–FR027; SC007,SC009 | CompleteTrackUploadTests.Late_finish_preserves_old_outlier_and_completion_freezes_final_bounds; GetActivityTrackHandlerTests.Completed_page_uses_frozen_bounds_and_fetches_only_limit_plus_one |
| T31 | FR017–FR018,FR022,FR030,FR035; SC012–SC013 | TrackReceiptRecoveryTests.Corrupt_membership_count_fails_safe_instead_of_synthesizing_a_replay; TrackReceiptRecoveryTests.Unknown_retained_outcome_version_fails_closed_without_guessing_the_receipt; TrackWriteFailureTests.Save_failures_use_only_explicit_mappings_and_never_reserve_a_batch; TrackReceiptRecoveryTests.Real_database_connection_refusal_uses_the_existing_safe_dependency_contract |
| T32 | FR033–FR034,FR040; SC010 | GetActivityTrackTests.Stable_1001_points_traverse_once_across_hosts_and_page_size_changes |
| T33 | FR002,FR034–FR035; SC010–SC012 | GetActivityTrackTests.Invalid_page_input_uses_the_shared_error_contract; GetActivityTrackTests.Empty_page_is_write_free_and_oversized_cursor_is_transport_validation; TrackCursorCompatibilityTests.Authenticated_but_invalid_cursor_contracts_fail_closed |
| T34 | FR034,FR038; SC010,SC014 | TrackCursorCompatibilityTests.Legacy_activity_payload_and_purpose_survive_shared_provider_extraction; TrackCursorCompatibilityTests.Tracking_tokens_survive_expired_prior_certificate_rotation_and_use_the_new_key |
| T35 | FR014,FR023–FR025,FR033; SC009–SC010 | TrackSynchronizationStatusTests.Status_uses_one_snapshot_across_concurrent_finish_and_point_upload; GetActivityTrackHandlerTests.Completed_page_uses_frozen_bounds_and_fetches_only_limit_plus_one; TrackingQueryBoundTests.Routine_queries_use_bounded_keysets_and_reads_execute_no_DML |
| T36 | FR035,FR038; SC011–SC012,SC014 | TrackingProblemDetailsTests.Incomplete_details_are_written_once_by_the_existing_problem_service; TrackingProblemDetailsTests.Unsupported_details_normalize_before_forbid_without_disclosing_validation_data; TrackingLifecycleEligibilityTests.Unsupported_media_and_ordinary_method_status_share_safe_problem_details_and_headers |
| T37 | FR015,FR036; SC001,SC012 | TrackingConfigurationTests.Invalid_tracking_limits_fail_at_startup; TrackingLimitsTests.Mutation_rate_rejection_preserves_retry_after_and_does_not_reserve_the_batch_key; UploadTrackBatchValidationTests.Actual_body_bytes_are_limited_even_without_content_length_and_rejected_key_is_reusable |
| T38 | FR002,FR037; SC011–SC012 | TrackingPrivacyTests.Location_is_private_and_exported_diagnostics_and_metrics_have_only_safe_dimensions |
| T39 | FR006–FR009,FR038–FR039; SC002,SC014 | TrackingMigrationTests.Upgrade_from_five_migrations_preserves_existing_activity_and_adds_only_internal_tracking_tables; TrackingConstraintTests.Physical_database_constraints_reject_invalid_location_metadata_keys_and_references; TrackSpatialPersistenceTests.Hundred_point_geographic_batch_round_trips_and_overlaps_preserve_first_provenance |
| T40 | FR004–FR005,FR038–FR040; SC014 | TrackingQueryBoundTests.Routine_queries_use_bounded_keysets_and_reads_execute_no_DML; TrackingBoundaryTests.Tracking_inner_layers_are_independent_of_transport_and_spatial_persistence; TrackingBoundaryTests.Tracking_persistence_does_not_depend_on_foreign_domain_aggregates |

## Final quality gate — 2026-12-08

- `dotnet restore Pace.sln`: passed; no new package/project introduced.
- `dotnet build Pace.sln --configuration Release --no-restore`: passed,0 warnings/0 errors (0.97s).
- `dotnet test --solution Pace.sln --configuration Debug`:494/494 succeeded,0 failed,0 skipped;2m13.745s. All three suites and prior SPEC001–004 regressions are included.
- An earlier complete gate passed480 tests. Fourteen additional physical database rejection cases then closed the T054 check/version/reception/completion/key coverage; the full24-case constraint suite and the final494-case gate passed.
- Migration `20261207022143_AddGpsTracking`: one additive migration after the historical five. All10 historical source/designer hashes and7 project files are unchanged; approved spec/source/checklist/constitution hashes are unchanged. Package/SDK policy files have no diff.
- EF pending-model check: no changes. Final idempotent SQL generated/reviewed at `/tmp/pace-005-final-review.sql` (24224bytes), never applied to a shared/production database. Fresh migration chains and isolated prior-five upgrades, prior Identity/Athlete/Activity/receipt retention, geometry axes/precision and actual physical check/PK/FK rejection are tested.
- Read-only SQL capture/keyset EXPLAIN, same-context Activity locking, first-root races, actual commit interruption, request cancellation, immutable Q1/Q2 facts, exported privacy metrics/traces, legacy tokens, expired-prior certificate rotation and actual new-key use all passed.
- All40 FR and14 SC are traced through T01–T40 above;59/59 implementation tasks are complete. Local documentation links pass. ADR0006 and prior Proposed ADRs remain Proposed; no maintainer acceptance is implied.
- Before/after implementation extension hooks are absent. requirements.md remains16/16 checked and unchanged.
- Runtime temporary keys/databases were used only in tests. No production OIDC provider/key mutation, worker, GPS metric calculation, image push or deployment was performed.
