namespace Pace.Application.Tracking;

public interface ITrackWriteRepository
{
    Task<TrackUploadSnapshot> LockOrCreateAsync(CanonicalTrackRequest request, DateTimeOffset receivedAtUtc, CancellationToken ct);
    Task<AcceptedTrackBatch?> FindAcceptedBatchAsync(Guid batchId, CancellationToken ct);
    Task<TrackBatchContext> LoadBatchContextAsync(IReadOnlyList<long> sequences, CancellationToken ct);
    Task StageBatchAsync(TrackBatchPersistence changes, CancellationToken ct);
    Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct);
    Task StageCompletionAsync(TrackUploadSnapshot completed, CancellationToken ct);
}
