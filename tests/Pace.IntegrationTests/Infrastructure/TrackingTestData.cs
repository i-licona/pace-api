namespace Pace.IntegrationTests.Infrastructure;

public sealed record TrackingPointInput(long SequenceNumber, double Latitude, double Longitude,
    DateTimeOffset RecordedAtUtc, double? AltitudeMeters = null, double? AccuracyMeters = null,
    double? SpeedMetersPerSecond = null, double? HeadingDegrees = null);

public sealed record TrackingTestData(ActivityTestData Owner, ActivityProcessingTestData Activity)
{
    public static async Task<TrackingTestData> CreateProcessingAsync(PaceApiFactory factory, CancellationToken ct)
    {
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        return new(owner, await ActivityProcessingTestData.CreateAsync(factory, client));
    }

    public TrackingPointInput Point(long sequence, DateTimeOffset? recordedAt = null) =>
        new(sequence, 19.4326077, -99.133208, recordedAt ?? Activity.Start.StartedAtUtc.AddSeconds(1),
            -2.5, 0, 0, 0);

    // The same actor opens independent signed-JWT service sessions against the durable database.
    public HttpClient Client(PaceApiFactory factory) => Owner.Client(factory);
    public Task<ActivityPersistedSnapshot> CaptureActivityAsync(PaceApiFactory factory) =>
        ActivityProcessingTestData.CaptureAsync(factory, Activity.Start.ActivityId);
}
