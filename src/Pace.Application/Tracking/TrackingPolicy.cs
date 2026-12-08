namespace Pace.Application.Tracking;

public sealed record TrackingPolicy(int MaxBatchPoints = 100, int MaxMissingRanges = 100,
    int WriteLockTimeoutSeconds = 5);
