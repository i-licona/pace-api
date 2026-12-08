using Microsoft.EntityFrameworkCore;
using Pace.Application.Tracking;
using Pace.Infrastructure.Persistence;
using Pace.Infrastructure.Tracking.Persistence;

namespace Pace.Infrastructure.Tracking;

internal sealed class EfTrackReadRepository(TrackingOperationContext operation) : ITrackReadRepository
{
    public async Task<TrackUploadSnapshot?> ReadUploadAsync(CancellationToken ct)
    {
        var (db, _, activity) = operation.Current();
        var row = await db.TrackUploads.AsNoTracking().SingleOrDefaultAsync(x => x.ActivityId == activity, ct);
        return row is null ? null : TrackReceiptDecoder.Upload(row);
    }
    public async Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct)
    {
        if (take is < 1 or > 101) throw new InvalidOperationException("Unbounded tracking gap read.");
        var (db, _, activity) = operation.Current();
        return await db.TrackMissingRanges.AsNoTracking().Where(x => x.ActivityId == activity)
            .OrderBy(x => x.FromSequence).Take(take).Select(x => new TrackSequenceRange(x.FromSequence, x.ToSequence)).ToArrayAsync(ct);
    }
    public async Task<IReadOnlyList<TrackPointSnapshot>> ReadPointsAsync(long afterSequence, int take, CancellationToken ct)
    {
        if (take is < 1 or > 501 || afterSequence < 0) throw new InvalidOperationException("Unbounded tracking point read.");
        var (db, _, activity) = operation.Current();
        var rows = await db.TrackPoints.AsNoTracking().Where(x => x.ActivityId == activity && x.SequenceNumber > afterSequence)
            .OrderBy(x => x.SequenceNumber).Take(take).ToArrayAsync(ct);
        return rows.Select(TrackReceiptDecoder.Point).ToArray();
    }
}
