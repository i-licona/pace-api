using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Pace.Application.Tracking;
using Pace.Infrastructure.Persistence;
using Pace.Infrastructure.Tracking.Persistence;

namespace Pace.Infrastructure.Tracking;

internal sealed class EfTrackWriteRepository(TrackingOperationContext operation) : ITrackWriteRepository
{
    private TrackUploadRow? root;

    public async Task<TrackUploadSnapshot> LockOrCreateAsync(CanonicalTrackRequest request, DateTimeOffset receivedAtUtc, CancellationToken ct)
    {
        var (db, _, activity) = operation.Current(true);
        operation.RecordEvidence(request);
        root = await db.TrackUploads.FromSqlInterpolated($"SELECT * FROM tracking.track_uploads WHERE activity_id = {activity} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (root is not null) return TrackReceiptDecoder.Upload(root);
        var version = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO tracking.track_uploads
                (activity_id,status,received_point_count,highest_received_sequence,created_at_utc,version)
            VALUES ({activity},'Receiving',0,0,{receivedAtUtc},{version})
            ON CONFLICT (activity_id) DO NOTHING
            """, ct);
        root = await db.TrackUploads.FromSqlInterpolated($"SELECT * FROM tracking.track_uploads WHERE activity_id = {activity} FOR UPDATE")
            .SingleAsync(ct);
        return TrackReceiptDecoder.Upload(root);
    }

    public async Task<AcceptedTrackBatch?> FindAcceptedBatchAsync(Guid batchId, CancellationToken ct)
    {
        var (db, _, activity) = operation.Current(true);
        return await ReadBatchAsync(db, activity, batchId, ct);
    }

    internal static async Task<AcceptedTrackBatch?> ReadBatchAsync(PaceDbContext db, Guid activity, Guid batchId, CancellationToken ct)
    {
        var row = await db.TrackBatches.AsNoTracking().SingleOrDefaultAsync(x => x.ActivityId == activity && x.BatchId == batchId, ct);
        if (row is null) return null;
        var points = await (from member in db.TrackBatchPoints.AsNoTracking()
                            join point in db.TrackPoints.AsNoTracking()
                                on new { member.ActivityId, member.SequenceNumber } equals new { point.ActivityId, point.SequenceNumber }
                            where member.ActivityId == activity && member.BatchId == batchId
                            orderby point.SequenceNumber
                            select point).Take(101).ToArrayAsync(ct);
        return TrackReceiptDecoder.Batch(row, points);
    }

    public async Task<TrackBatchContext> LoadBatchContextAsync(IReadOnlyList<long> sequences, CancellationToken ct)
    {
        if (sequences.Count is < 1 or > 100) throw new InvalidOperationException("Unbounded tracking query.");
        var (db, _, activity) = operation.Current(true);
        var positions = sequences.ToArray();
        var existing = await db.TrackPoints.AsNoTracking()
            .Where(x => x.ActivityId == activity && positions.Contains(x.SequenceNumber)).ToArrayAsync(ct);
        var neighbors = await db.TrackPoints.FromSqlInterpolated($"""
            SELECT DISTINCT p.* FROM unnest({positions}::bigint[]) AS s(seq)
            CROSS JOIN LATERAL (
                (SELECT * FROM tracking.track_points WHERE activity_id = {activity}
                    AND sequence_number < s.seq ORDER BY sequence_number DESC LIMIT 1)
                UNION ALL
                (SELECT * FROM tracking.track_points WHERE activity_id = {activity}
                    AND sequence_number > s.seq ORDER BY sequence_number LIMIT 1)
            ) AS p
            """).AsNoTracking().ToArrayAsync(ct);
        var gaps = await db.TrackMissingRanges.FromSqlInterpolated($"""
            SELECT DISTINCT g.* FROM unnest({positions}::bigint[]) AS s(seq)
            CROSS JOIN LATERAL (
                SELECT * FROM tracking.track_missing_ranges WHERE activity_id = {activity}
                    AND from_sequence <= s.seq ORDER BY from_sequence DESC LIMIT 1
            ) AS g WHERE g.to_sequence >= s.seq
            """).AsNoTracking().ToArrayAsync(ct);
        return new(existing.Select(TrackReceiptDecoder.Point).ToArray(), neighbors.Select(TrackReceiptDecoder.Point).ToArray(),
            gaps.Select(g => new TrackSequenceRange(g.FromSequence, g.ToSequence)).ToArray());
    }

    public Task StageBatchAsync(TrackBatchPersistence changes, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (db, _, activity) = operation.Current(true);
        if (root is null || changes.Upload.ActivityId != activity || changes.RecognizedPoints.Count is < 1 or > 100)
            throw new InvalidOperationException("Tracking changes do not match the locked upload.");
        db.TrackBatches.Add(new()
        {
            ActivityId = activity, BatchId = changes.BatchId, PointCount = changes.RecognizedPoints.Count,
            FirstSequenceNumber = changes.RecognizedPoints.Min(p => p.SequenceNumber),
            LastSequenceNumber = changes.RecognizedPoints.Max(p => p.SequenceNumber), ReceivedAtUtc = changes.ReceivedAtUtc
        });
        foreach (var point in changes.NewPoints)
            db.TrackPoints.Add(new()
            {
                ActivityId = activity, SequenceNumber = point.SequenceNumber,
                Location = new Point(point.Longitude, point.Latitude) { SRID = 4326 },
                RecordedAtUtc = point.RecordedAtUtc, AltitudeMeters = point.AltitudeMeters, AccuracyMeters = point.AccuracyMeters,
                SpeedMetersPerSecond = point.SpeedMetersPerSecond, HeadingDegrees = point.HeadingDegrees,
                ReceivedAtUtc = changes.ReceivedAtUtc, FirstBatchId = changes.BatchId
            });
        foreach (var point in changes.RecognizedPoints)
            db.TrackBatchPoints.Add(new() { ActivityId = activity, BatchId = changes.BatchId, SequenceNumber = point.SequenceNumber });
        var added = changes.AddedGaps.ToDictionary(g => g.From);
        foreach (var gap in changes.RemovedGaps)
        {
            var row = new TrackMissingRangeRow { ActivityId = activity, FromSequence = gap.From, ToSequence = gap.To };
            db.Attach(row);
            if (added.Remove(gap.From, out var replacement)) row.ToSequence = replacement.To;
            else db.Remove(row);
        }
        foreach (var gap in added.Values)
            db.TrackMissingRanges.Add(new() { ActivityId = activity, FromSequence = gap.From, ToSequence = gap.To });
        TrackReceiptDecoder.Update(root, changes.Upload);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<TrackSequenceRange>> ReadMissingRangesAsync(int take, CancellationToken ct)
    {
        if (take is < 1 or > 101) throw new InvalidOperationException("Unbounded completion gap read.");
        var (db, _, activity) = operation.Current(true);
        return await db.TrackMissingRanges.AsNoTracking().Where(x => x.ActivityId == activity)
            .OrderBy(x => x.FromSequence).Take(take).Select(x => new TrackSequenceRange(x.FromSequence, x.ToSequence)).ToArrayAsync(ct);
    }

    public Task StageCompletionAsync(TrackUploadSnapshot completed, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (_, _, activity) = operation.Current(true);
        if (root is null || completed.ActivityId != activity) throw new InvalidOperationException("No locked upload.");
        TrackReceiptDecoder.Update(root, completed);
        return Task.CompletedTask;
    }
}
