namespace Pace.Domain.Tracking;

/// <summary>A small immutable upload state; route facts and gap history are never aggregate collections.</summary>
public sealed class TrackUpload
{
    public Guid ActivityId { get; }
    public long ReceivedPointCount { get; }
    public long HighestReceivedSequence { get; }
    public bool Completed { get; }
    public TrackUpload(Guid activityId, long receivedPointCount, long highestReceivedSequence, bool completed)
    {
        if (activityId == Guid.Empty || receivedPointCount < 0 || highestReceivedSequence < receivedPointCount ||
            (receivedPointCount == 0) != (highestReceivedSequence == 0))
            throw new InvalidOperationException("Invalid stored tracking state.");
        ActivityId = activityId; ReceivedPointCount = receivedPointCount;
        HighestReceivedSequence = highestReceivedSequence; Completed = completed;
    }

    public TrackCompletionChangeSet PlanCompletion(CompletionManifest manifest, bool hasMissingRanges,
        TrackActivityBounds bounds, DateTimeOffset receivedAtUtc)
    {
        if (Completed) throw new TrackRuleException(TrackRule.UploadCompleted, "completionOperationId");
        if (manifest.ActivityId != ActivityId || bounds.FinishedAtUtc is null)
            throw new InvalidOperationException("Completion requires the owned final activity interval.");
        if (manifest.ExpectedPointCount != ReceivedPointCount || manifest.LastSequenceNumber != HighestReceivedSequence || hasMissingRanges)
            throw new TrackRuleException(TrackRule.Incomplete, "manifest");
        return new(manifest, ReceivedPointCount, receivedAtUtc, bounds, Guid.NewGuid());
    }

    public TrackChangeSet PlanBatch(TrackBatch batch, IReadOnlyList<TrackPoint> existing,
        IReadOnlyList<TrackPoint> neighbors, IReadOnlyList<MissingSequenceRange> touchedGaps,
        TrackActivityBounds bounds, DateTimeOffset receivedAtUtc)
    {
        if (Completed) throw new TrackRuleException(TrackRule.UploadCompleted, "batchId");
        if (batch.ActivityId != ActivityId || existing.Count > 100 || neighbors.Count > 200 || touchedGaps.Count > 100)
            throw new InvalidOperationException("Invalid bounded tracking candidate.");
        var known = existing.ToDictionary(p => p.SequenceNumber);
        var additions = new List<TrackPoint>();
        foreach (var point in batch.Points)
        {
            if (known.TryGetValue(point.SequenceNumber, out var old))
            {
                if (old != point) throw new TrackRuleException(TrackRule.PointConflict, "sequenceNumber");
            }
            else
            {
                if (!bounds.Contains(point.RecordedAtUtc) ||
                    point.RecordedAtUtc.UtcTicks - receivedAtUtc.UtcTicks > 5 * TimeSpan.TicksPerMinute)
                    throw new TrackRuleException(TrackRule.Timestamp, "recordedAtUtc");
                additions.Add(point);
            }
        }
        var ordered = batch.Points.Concat(existing).Concat(neighbors).GroupBy(x => x.SequenceNumber)
            .Select(g => g.First()).OrderBy(x => x.SequenceNumber).ToArray();
        for (var i = 1; i < ordered.Length; i++)
            if (ordered[i].RecordedAtUtc < ordered[i - 1].RecordedAtUtc)
                throw new TrackRuleException(TrackRule.Timestamp, "recordedAtUtc");

        var gaps = touchedGaps.ToList();
        var highest = HighestReceivedSequence;
        foreach (var point in additions)
        {
            var sequence = point.SequenceNumber;
            if (sequence > highest)
            {
                if (sequence - highest > 1) gaps.Add(new(highest + 1, sequence - 1));
                highest = sequence;
            }
            else
            {
                var index = gaps.FindIndex(g => g.From <= sequence && sequence <= g.To);
                if (index < 0) throw new InvalidOperationException("Stored tracking gap state disagrees with points.");
                var gap = gaps[index]; gaps.RemoveAt(index);
                if (gap.From < sequence) gaps.Add(new(gap.From, sequence - 1));
                if (sequence < gap.To) gaps.Add(new(sequence + 1, gap.To));
            }
        }
        return new(Array.AsReadOnly(additions.ToArray()),
            Array.AsReadOnly(touchedGaps.Except(gaps).ToArray()),
            Array.AsReadOnly(gaps.Except(touchedGaps).OrderBy(g => g.From).ToArray()),
            checked(ReceivedPointCount + additions.Count), highest, receivedAtUtc, Guid.NewGuid());
    }
}
