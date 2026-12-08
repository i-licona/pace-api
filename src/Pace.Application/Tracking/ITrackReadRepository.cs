namespace Pace.Application.Tracking;

public interface ITrackReadRepository
{
    Task<TrackUploadSnapshot?> ReadUploadAsync(CancellationToken ct);
    Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct);
    Task<IReadOnlyList<TrackPointSnapshot>> ReadPointsAsync(long afterSequence, int take, CancellationToken ct);
}
